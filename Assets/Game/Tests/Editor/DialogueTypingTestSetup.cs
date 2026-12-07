using NUnit.Framework;
using Rpg.Runtime;

// No namespace: applies to every test in this assembly.
/// <summary>
/// Automated tests read every dialogue page at once (instant typing), so a
/// scripted Submit lands on the scene's control rather than finishing a line
/// that is still typing. The typing itself, and the next control that stands
/// while a line types in play, are covered by RpgDialoguePagerTests,
/// which set the speed they need.
/// </summary>
[SetUpFixture]
public sealed class DialogueTypingTestSetup
{
    private float savedCharactersPerSecond;

    [OneTimeSetUp]
    public void ReadEveryPageAtOnce()
    {
        savedCharactersPerSecond = RpgDialoguePager.CharactersPerSecond;
        RpgDialoguePager.CharactersPerSecond = 0f;
    }

    [OneTimeTearDown]
    public void RestoreTypingSpeed()
    {
        RpgDialoguePager.CharactersPerSecond = savedCharactersPerSecond;
    }
}
