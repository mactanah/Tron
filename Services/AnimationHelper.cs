namespace Tron.Services;

public static class AnimationHelper
{
    public static async Task AnimateInAsync(VisualElement element)
    {
        element.Opacity = 0;
        element.TranslationY = 24;
        element.Scale = 0.98;

        await Task.WhenAll(
            element.FadeTo(1, 420, Easing.CubicOut),
            element.TranslateTo(0, 0, 420, Easing.CubicOut),
            element.ScaleTo(1, 420, Easing.CubicOut));
    }

    public static async Task PulseAsync(VisualElement element)
    {
        await element.ScaleTo(1.04, 120, Easing.CubicOut);
        await element.ScaleTo(1, 140, Easing.CubicIn);
    }
}
