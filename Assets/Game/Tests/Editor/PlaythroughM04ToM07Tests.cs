using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The second playthrough round: from the memorial square to the end of
    /// the M07 voyage home with a gamepad only, this time taking every side
    /// trip the cards offer (the White Reed show, Luting, Zhongling), walking
    /// the large maps (the M04 wharf, the roads, Red Salt harbor, the mine
    /// camp) with the stick, and answering choices as a player who presses A
    /// and moves down when A changes nothing, so not only the first option is
    /// taken. Once, on first reaching Red Salt harbor, it pauses with Start,
    /// returns to the title and presses Continue, then plays on from there.
    /// Frames "playthrough-m04-m07-*" are captured at each new screen.
    /// </summary>
    public sealed class PlaythroughM04ToM07Tests
    {
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator AControllerPlayerTakesTheSideTripsAndPlaysOnToTheVoyageHome()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Everything that lambdas capture lives past the domain reload of
            // entering play mode only if it is made afterwards.
            yield return PlayRun();
            yield return new ExitPlayMode();
        }

        private static IEnumerator PlayRun()
        {
            bool? playedAtStart = null;
            var run = new PlaythroughRun
            {
                Prefix = "playthrough-m04-m07",
                SideTrips = true,
                LargeMaps = true,
                ReloadAtRedSalt = true,
                DoneName = "M07",
                Seconds = 1500f,
                Done = () =>
                {
                    bool played = M07ExtractionFacts.TryReadReturnVoyage(out M07ReturnVoyageOutcome voyage) &&
                        voyage != M07ReturnVoyageOutcome.NotPlayed;
                    if (playedAtStart == null)
                    {
                        playedAtStart = played;
                        Assert.That(played, Is.False, "The run starts without a voyage home already in memory.");
                    }
                    return played;
                },
            };
            yield return PlaythroughM00ToM03Tests.Play(run);
            Assert.That(run.Reloaded, Is.True, "The run paused, went back to the title and continued once.");
        }
    }
}
