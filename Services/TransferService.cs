using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Tron.Models;

namespace Tron.Services;

public class TransferService
{
    private const int Port = 5000;
    private const int BufferSize = 1024 * 128;
    private const int PlainChunkSize = 1024 * 64;

    private readonly SettingsService _settings;
    private readonly HistoryService _history;
    private readonly IBackgroundTransferService _background;

    private TcpListener? _listener;
    private CancellationTokenSource? _receiveCts;
    private bool _isReceiving;
    private bool _isSending;
    private volatile bool _isPaused;

    public event Action<TransferProgressInfo>? ProgressChanged;
    public Func<string, string, long, Task<bool>>? ApprovalHandler { get; set; }
    public bool IsPaused => _isPaused;

    public TransferService(SettingsService settings, HistoryService history, IBackgroundTransferService background)
    {
        _settings = settings;
        _history = history;
        _background = background;
    }

    public void Pause() => _isPaused = true;
    public void Resume() => _isPaused = false;

    public async Task SendFilesAsync(string receiverIp, IEnumerable<SelectedTransferFile> files, CancellationToken cancellationToken)
    {
        _isSending = true;
        _isPaused = false;
        await _background.StartAsync("Tron is sending files in the background.");

        try
        {
            foreach (var file in files)
            {
                await SendFileAsync(receiverIp, file.FullPath, file.TransferName, cancellationToken);
            }
        }
        finally
        {
            _isSending = false;
            await StopBackgroundIfIdleAsync();
        }
    }

    public async Task SendFileAsync(string receiverIp, string filePath, string transferName, CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(filePath);
        var fileSize = fileInfo.Length;
        var hash = await ComputeHashAsync(filePath, cancellationToken);
        var useEncryption = _settings.EncryptionEnabled;

        using var client = new TcpClient();
        await client.ConnectAsync(receiverIp, Port, cancellationToken);

        await using var stream = client.GetStream();

        await WriteStringAsync(stream, transferName, cancellationToken);
        await WriteLongAsync(stream, fileSize, cancellationToken);
        await WriteStringAsync(stream, hash, cancellationToken);
        await stream.WriteAsync(new[] { useEncryption ? (byte)1 : (byte)0 }, cancellationToken);

        ECDiffieHellman? ecdh = null;
        byte[]? aesKey = null;

        if (useEncryption)
        {
            ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            await WriteBytesAsync(stream, ecdh.ExportSubjectPublicKeyInfo(), cancellationToken);
        }

        var resumeOffset = await ReadLongAsync(stream, cancellationToken);

        if (resumeOffset < 0)
            throw new InvalidOperationException("Receiver rejected the file.");

        if (useEncryption)
        {
            var receiverPublicKey = await ReadBytesAsync(stream, cancellationToken);
            using var receiverKey = ECDiffieHellman.Create();
            receiverKey.ImportSubjectPublicKeyInfo(receiverPublicKey, out _);
            aesKey = ecdh!.DeriveKeyMaterial(receiverKey.PublicKey);
        }

        await using var fileStream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            useAsync: true);

        if (resumeOffset > 0 && resumeOffset < fileSize)
            fileStream.Seek(resumeOffset, SeekOrigin.Begin);

        var stopwatch = Stopwatch.StartNew();
        long sent = resumeOffset;

        if (useEncryption)
        {
            using var aes = new AesGcm(aesKey!, 16);
            var plain = new byte[PlainChunkSize];

            while (sent < fileSize)
            {
                await WaitIfPausedAsync(cancellationToken);

                var toRead = (int)Math.Min(plain.Length, fileSize - sent);
                var read = await fileStream.ReadAsync(plain.AsMemory(0, toRead), cancellationToken);

                if (read == 0)
                    break;

                var nonce = RandomNumberGenerator.GetBytes(12);
                var cipher = new byte[read];
                var tag = new byte[16];

                aes.Encrypt(nonce, plain.AsSpan(0, read), cipher, tag);

                var payload = nonce.Concat(tag).Concat(cipher).ToArray();
                await WriteIntAsync(stream, payload.Length, cancellationToken);
                await stream.WriteAsync(payload, cancellationToken);

                sent += read;
                ReportProgress(transferName, sent, fileSize, true, stopwatch, resumeOffset);
            }
        }
        else
        {
            var buffer = new byte[BufferSize];
            int read;

            while ((read = await fileStream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await WaitIfPausedAsync(cancellationToken);

                await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                sent += read;
                ReportProgress(transferName, sent, fileSize, true, stopwatch, resumeOffset);
            }
        }

        await stream.FlushAsync(cancellationToken);
        ecdh?.Dispose();

        ProgressChanged?.Invoke(new TransferProgressInfo
        {
            FileName = transferName,
            BytesTransferred = fileSize,
            TotalBytes = fileSize,
            IsSending = true,
            IsCompleted = true,
            Message = $"Sent {Path.GetFileName(transferName)}"
        });

        _history.Add(new HistoryEntry
        {
            FileName = Path.GetFileName(transferName),
            FilePath = filePath,
            Size = fileSize,
            Device = receiverIp,
            Direction = "Sent",
            Status = "Completed"
        });
    }

    public async Task StartReceivingAsync()
    {
        if (_listener != null)
            return;

        if (!_settings.IsVisibleToNearby)
        {
            ProgressChanged?.Invoke(new TransferProgressInfo
            {
                Message = "Tron is hidden from nearby devices."
            });
            return;
        }

        _isReceiving = true;
        _isPaused = false;
        await _background.StartAsync("Tron is ready to receive files.");

        _receiveCts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();

        Task.Run(() => ReceiveLoopAsync(_receiveCts.Token));
    }

    public async void StopReceiving()
    {
        _isReceiving = false;
        _receiveCts?.Cancel();
        _listener?.Stop();
        _listener = null;

        await StopBackgroundIfIdleAsync();
    }

    public void CancelReceiving()
    {
        StopReceiving();

        ProgressChanged?.Invoke(new TransferProgressInfo
        {
            Message = "Receiving cancelled."
        });
    }

    private async Task StopBackgroundIfIdleAsync()
    {
        if (!_isReceiving && !_isSending)
            await _background.StopAsync();
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var client = await _listener!.AcceptTcpClientAsync(cancellationToken);
                _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
            }
            catch
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using var tcp = client;

        try
        {
            await _background.StartAsync("Tron is receiving a file in the background.");

            await using var stream = tcp.GetStream();

            var senderIp = ((IPEndPoint)tcp.Client.RemoteEndPoint!).Address.ToString();
            var transferName = await ReadStringAsync(stream, cancellationToken);
            var fileSize = await ReadLongAsync(stream, cancellationToken);
            var expectedHash = await ReadStringAsync(stream, cancellationToken);
            var useEncryption = await ReadByteAsync(stream, cancellationToken) == 1;

            ECDiffieHellman? ecdh = null;
            byte[]? aesKey = null;
            byte[]? senderPublicKey = null;

            if (useEncryption)
            {
                senderPublicKey = await ReadBytesAsync(stream, cancellationToken);
                ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            }

            if (_settings.IsBlocked(senderIp))
            {
                await WriteLongAsync(stream, -1, cancellationToken);
                return;
            }

            var approved = true;
            var trusted = _settings.IsTrusted(senderIp);

            if ((!trusted || !_settings.AutoAcceptTrusted) && ApprovalHandler != null)
            {
                approved = await ApprovalHandler.Invoke(senderIp, transferName, fileSize);
            }

            if (!approved)
            {
                await WriteLongAsync(stream, -1, cancellationToken);
                return;
            }

            var safeRelativePath = MakeSafeRelativePath(transferName);
            var finalPath = Path.Combine(_settings.FilesFolder, safeRelativePath);
            var finalFolder = Path.GetDirectoryName(finalPath)!;
            Directory.CreateDirectory(finalFolder);

            var skipDuplicate = false;

            if (File.Exists(finalPath))
            {
                if (_settings.DuplicateMode == "Skip")
                {
                    skipDuplicate = true;
                }
                else if (_settings.DuplicateMode == "Rename")
                {
                    finalPath = MakeUniquePath(finalPath);
                }
            }

            if (skipDuplicate)
            {
                await WriteLongAsync(stream, fileSize, cancellationToken);

                if (useEncryption)
                {
                    await WriteBytesAsync(stream, ecdh!.ExportSubjectPublicKeyInfo(), cancellationToken);
                }

                ProgressChanged?.Invoke(new TransferProgressInfo
                {
                    FileName = transferName,
                    BytesTransferred = fileSize,
                    TotalBytes = fileSize,
                    IsCompleted = true,
                    Message = $"Skipped duplicate {Path.GetFileName(transferName)}"
                });

                _history.Add(new HistoryEntry
                {
                    FileName = Path.GetFileName(transferName),
                    FilePath = finalPath,
                    Size = fileSize,
                    Device = senderIp,
                    Direction = "Received",
                    Status = "Skipped duplicate"
                });

                ecdh?.Dispose();
                return;
            }

            var partPath = finalPath + ".part";
            long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;

            if (existing > fileSize)
            {
                File.Delete(partPath);
                existing = 0;
            }

            await WriteLongAsync(stream, existing, cancellationToken);

            if (useEncryption)
            {
                using var senderKey = ECDiffieHellman.Create();
                senderKey.ImportSubjectPublicKeyInfo(senderPublicKey!, out _);
                aesKey = ecdh!.DeriveKeyMaterial(senderKey.PublicKey);

                await WriteBytesAsync(stream, ecdh.ExportSubjectPublicKeyInfo(), cancellationToken);
            }

            await using var output = new FileStream(
                partPath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                useAsync: true);

            var stopwatch = Stopwatch.StartNew();
            long received = existing;

            if (useEncryption)
            {
                using var aes = new AesGcm(aesKey!, 16);

                while (received < fileSize)
                {
                    await WaitIfPausedAsync(cancellationToken);

                    var payloadLength = await ReadIntAsync(stream, cancellationToken);
                    var payload = await ReadExactAsync(stream, payloadLength, cancellationToken);

                    var nonce = payload.AsSpan(0, 12);
                    var tag = payload.AsSpan(12, 16);
                    var cipher = payload.AsSpan(28);
                    var plain = new byte[cipher.Length];

                    aes.Decrypt(nonce, cipher, tag, plain);

                    await output.WriteAsync(plain, cancellationToken);
                    received += plain.Length;
                    ReportProgress(transferName, received, fileSize, false, stopwatch, existing);
                }
            }
            else
            {
                var buffer = new byte[BufferSize];

                while (received < fileSize)
                {
                    await WaitIfPausedAsync(cancellationToken);

                    var toRead = (int)Math.Min(buffer.Length, fileSize - received);
                    var read = await stream.ReadAsync(buffer.AsMemory(0, toRead), cancellationToken);

                    if (read == 0)
                        break;

                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    received += read;
                    ReportProgress(transferName, received, fileSize, false, stopwatch, existing);
                }
            }

            await output.FlushAsync(cancellationToken);
            output.Close();
            ecdh?.Dispose();

            if (received != fileSize)
            {
                ProgressChanged?.Invoke(new TransferProgressInfo
                {
                    FileName = transferName,
                    BytesTransferred = received,
                    TotalBytes = fileSize,
                    Message = "Transfer interrupted. Resume is available."
                });

                _history.Add(new HistoryEntry
                {
                    FileName = Path.GetFileName(transferName),
                    FilePath = partPath,
                    Size = received,
                    Device = senderIp,
                    Direction = "Received",
                    Status = "Interrupted"
                });

                return;
            }

            var actualHash = await ComputeHashAsync(partPath, cancellationToken);

            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(partPath);

                ProgressChanged?.Invoke(new TransferProgressInfo
                {
                    FileName = transferName,
                    BytesTransferred = received,
                    TotalBytes = fileSize,
                    Message = "Checksum failed. File was rejected."
                });

                _history.Add(new HistoryEntry
                {
                    FileName = Path.GetFileName(transferName),
                    FilePath = partPath,
                    Size = fileSize,
                    Device = senderIp,
                    Direction = "Received",
                    Status = "Checksum failed"
                });

                return;
            }

            if (File.Exists(finalPath))
                File.Delete(finalPath);

            File.Move(partPath, finalPath);

            ProgressChanged?.Invoke(new TransferProgressInfo
            {
                FileName = transferName,
                BytesTransferred = fileSize,
                TotalBytes = fileSize,
                IsCompleted = true,
                Message = $"Received {Path.GetFileName(transferName)}"
            });

            _history.Add(new HistoryEntry
            {
                FileName = Path.GetFileName(transferName),
                FilePath = finalPath,
                Size = fileSize,
                Device = senderIp,
                Direction = "Received",
                Status = "Completed"
            });
        }
        catch
        {
            ProgressChanged?.Invoke(new TransferProgressInfo
            {
                Message = "Receive failed or was interrupted."
            });
        }
    }

    private void ReportProgress(string fileName, long transferred, long total, bool isSending, Stopwatch stopwatch, long startOffset)
    {
        var elapsed = Math.Max(stopwatch.Elapsed.TotalSeconds, 0.001);
        var moved = Math.Max(transferred - startOffset, 0);
        var speed = moved / elapsed;
        var remaining = Math.Max(total - transferred, 0);
        var eta = speed <= 0 ? 0 : remaining / speed;

        ProgressChanged?.Invoke(new TransferProgressInfo
        {
            FileName = fileName,
            BytesTransferred = transferred,
            TotalBytes = total,
            IsSending = isSending,
            SpeedBytesPerSecond = speed,
            EtaSeconds = eta,
            Message = isSending ? $"Sending {Path.GetFileName(fileName)}" : $"Receiving {Path.GetFileName(fileName)}"
        });
    }

    private async Task WaitIfPausedAsync(CancellationToken cancellationToken)
    {
        while (_isPaused)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(200, cancellationToken);
        }
    }

    private static string MakeSafeRelativePath(string transferName)
    {
        var parts = transferName
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p != "." && p != "..")
            .Select(p => string.Join("_", p.Split(Path.GetInvalidFileNameChars())))
            .ToArray();

        return parts.Length == 0 ? "tron-file" : Path.Combine(parts);
    }

    private static string MakeUniquePath(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        var candidate = path;
        var counter = 1;

        while (File.Exists(candidate))
        {
            candidate = Path.Combine(folder, $"{name} ({counter}){extension}");
            counter++;
        }

        return candidate;
    }

    private static async Task<string> ComputeHashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, true);
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, cancellationToken);
        return Convert.ToHexString(hash);
    }

    private static async Task WriteStringAsync(NetworkStream stream, string value, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        await WriteIntAsync(stream, bytes.Length, cancellationToken);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async Task<string> ReadStringAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var length = await ReadIntAsync(stream, cancellationToken);
        var bytes = await ReadExactAsync(stream, length, cancellationToken);
        return Encoding.UTF8.GetString(bytes);
    }

    private static async Task WriteBytesAsync(NetworkStream stream, byte[] bytes, CancellationToken cancellationToken)
    {
        await WriteIntAsync(stream, bytes.Length, cancellationToken);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async Task<byte[]> ReadBytesAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var length = await ReadIntAsync(stream, cancellationToken);
        return await ReadExactAsync(stream, length, cancellationToken);
    }

    private static async Task<byte> ReadByteAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var bytes = await ReadExactAsync(stream, 1, cancellationToken);
        return bytes[0];
    }

    private static async Task WriteIntAsync(NetworkStream stream, int value, CancellationToken cancellationToken)
    {
        var bytes = BitConverter.GetBytes(value);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async Task<int> ReadIntAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var bytes = await ReadExactAsync(stream, 4, cancellationToken);
        return BitConverter.ToInt32(bytes, 0);
    }

    private static async Task WriteLongAsync(NetworkStream stream, long value, CancellationToken cancellationToken)
    {
        var bytes = BitConverter.GetBytes(value);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async Task<long> ReadLongAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var bytes = await ReadExactAsync(stream, 8, cancellationToken);
        return BitConverter.ToInt64(bytes, 0);
    }

    private static async Task<byte[]> ReadExactAsync(NetworkStream stream, int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        var offset = 0;

        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset), cancellationToken);

            if (read == 0)
                throw new IOException("Connection closed.");

            offset += read;
        }

        return buffer;
    }
}
