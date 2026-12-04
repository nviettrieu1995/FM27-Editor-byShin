using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop.Theme;

public static class Loc
{
    static readonly List<WeakReference<Action>> Listeners = [];
    public static UiLanguage Language { get; private set; } = UiLanguage.Vietnamese;
    public static bool IsVi => Language == UiLanguage.Vietnamese;

    public static void SetLanguage(UiLanguage language)
    {
        if (Language == language) return;
        Language = language;
        NotifyAll();
    }

    public static string T(string en, string vi) => IsVi ? vi : en;

    public static void Bind(Action apply)
    {
        apply();
        lock (Listeners)
        {
            Listeners.Add(new WeakReference<Action>(apply));
        }
    }

    static void NotifyAll()
    {
        List<Action> live = [];
        lock (Listeners)
        {
            for (int i = Listeners.Count - 1; i >= 0; i--)
            {
                if (Listeners[i].TryGetTarget(out var act))
                    live.Add(act);
                else
                    Listeners.RemoveAt(i);
            }
        }
        foreach (var act in live) act();
    }
}
