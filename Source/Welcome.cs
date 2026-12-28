namespace RimAccessories;

// GameComponentUpdate runs after loading and also runs while the colony is
// paused. Keep the receipt in mod settings, independent of the save file.
public sealed class Welcome : GameComponent
{
    private bool finished;
    public Welcome(Game game) { }

    public override void GameComponentUpdate()
    {
        if (finished || !Ready || Current.ProgramState != ProgramState.Playing ||
            Scribe.mode != LoadSaveMode.Inactive || Find.LetterStack == null)
            return;

        finished = true;
        Deliver(Pref, letter => Find.LetterStack.ReceiveLetter(letter), AccessoriesMod.Instance.WriteSettings);
    }

    internal static void Deliver(Preferences settings, Action<ChoiceLetter> receive, Action save)
    {
        if (settings.WelcomeSent)
            return;

        string title = T("RA_WelcomeTitle", "Set up RimAccessories");
        string message = T("RA_WelcomeStart", "Open the game menu and go to Mod settings → RimAccessories-边缘饰品 → Gear. Click Scan gear to find apparel from your active mods.")
            + "\n\n" + T("RA_WelcomeRules", "Neckwear that covers just the neck is assigned automatically. For other items, select the ones you want and click Apply suggested or Edit. Each category starts with one slot. Use Slots and Races to adjust capacity.")
            + "\n\n" + T("RA_WelcomeFinish", "Select a colonist and open Gear to see the accessory panel on the right. After changing your mod list, scan again. Your custom rules will be kept.");
        var letter = LetterMaker.MakeLetter(title, message, LetterDefOf.NeutralEvent);
        receive(letter);
        settings.WelcomeSent = true;
        save();
    }
}
