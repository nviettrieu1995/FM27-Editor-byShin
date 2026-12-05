using ShinryoOrigin.Core.Domain;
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

    public static string PositionLabel(PositionSlot slot) => slot switch
    {
        PositionSlot.Goalkeeper => T("GK · Goalkeeper", "GK · Thủ môn"),
        PositionSlot.DefenderLeft => T("DL · Left Back", "DL · Hậu vệ trái"),
        PositionSlot.DefenderCentral => T("DC · Centre Back", "DC · Trung vệ"),
        PositionSlot.DefenderRight => T("DR · Right Back", "DR · Hậu vệ phải"),
        PositionSlot.WingBackLeft => T("WBL · Left Wing Back", "WBL · Hậu vệ biên trái"),
        PositionSlot.WingBackRight => T("WBR · Right Wing Back", "WBR · Hậu vệ biên phải"),
        PositionSlot.DefensiveMidfielder => T("DM · Defensive Mid", "DM · Tiền vệ phòng ngự"),
        PositionSlot.MidfielderLeft => T("ML · Left Mid", "ML · Tiền vệ trái"),
        PositionSlot.MidfielderCentral => T("MC · Central Mid", "MC · Tiền vệ trung tâm"),
        PositionSlot.MidfielderRight => T("MR · Right Mid", "MR · Tiền vệ phải"),
        PositionSlot.AttackingMidLeft => T("AML · Left Winger", "AML · Tiền đạo cánh trái"),
        PositionSlot.AttackingMidCentral => T("AMC · Attacking Mid", "AMC · Hộ công"),
        PositionSlot.AttackingMidRight => T("AMR · Right Winger", "AMR · Tiền đạo cánh phải"),
        PositionSlot.Striker => T("ST · Striker", "ST · Tiền đạo cắm"),
        _ => slot.ToString(),
    };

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
