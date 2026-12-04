using System;

namespace Rpg.Soundwell
{
    /// <summary>
    /// The localized, scene-independent player-facing copy for one M00 call.
    /// The roll-call sequence remains the only authority for choices and outcome.
    /// A future UGUI scene may render these strings without duplicating rules.
    /// </summary>
    public sealed class M00RollCallBeat
    {
        internal M00RollCallBeat(int callNumber, string speakerLine, string guidance,
            string[] choices, string identityRevealValue, bool finished)
        {
            CallNumber = callNumber;
            SpeakerLine = speakerLine;
            Guidance = guidance;
            Choices = choices ?? Array.Empty<string>();
            IdentityRevealValue = identityRevealValue;
            Finished = finished;
        }

        public int CallNumber { get; }
        public string SpeakerLine { get; }
        public string Guidance { get; }
        public string[] Choices { get; }
        public string IdentityRevealValue { get; }
        public bool Finished { get; }
        public bool CanRespond => Choices != null && Choices.Length == 3;
    }

    public static class M00RollCallDialogue
    {
        private static readonly string[] NoChoices = Array.Empty<string>();

        // M9: copy from tools/localization/strings/m00_rollcall_meeting.json,
        // read in the requested locale whatever the current UI language.
        private static string Copy(string key, bool chinese) =>
            SoundwellUiLocalization.Get(key, chinese
                ? SoundwellUiLocalization.Chinese : SoundwellUiLocalization.English);

        public static M00RollCallBeat Describe(M00RollCallSequence sequence, bool chinese)
        {
            if (sequence == null)
                throw new ArgumentNullException(nameof(sequence));
            if (!sequence.IsStarted)
                throw new InvalidOperationException("M00 dialogue requires a started roll call.");

            int call = sequence.CallsMade;
            if (sequence.IsComplete)
            {
                string closing;
                switch (sequence.Outcome)
                {
                    case M00RollCallOutcome.AnsweredFirst:
                    case M00RollCallOutcome.AnsweredSecond:
                    case M00RollCallOutcome.AnsweredThird:
                        closing = Copy(sequence.Outcome == M00RollCallOutcome.AnsweredThird
                            ? "m00.rollcall.closing.answered_third"
                            : "m00.rollcall.closing.answered", chinese);
                        break;
                    case M00RollCallOutcome.LeftCrowd:
                        closing = Copy("m00.rollcall.closing.left_crowd", chinese);
                        break;
                    case M00RollCallOutcome.Silent:
                        closing = Copy("m00.rollcall.closing.silent", chinese);
                        break;
                    default:
                        throw new InvalidOperationException("The completed roll call has no recorded outcome.");
                }

                return new M00RollCallBeat(call, closing,
                    Copy("m00.rollcall.guidance.closing", chinese),
                    NoChoices, sequence.IdentityRevealValue, true);
            }

            // Chinese counts the call in words (第一遍); English uses the digit.
            string spoken = string.Format(Copy("m00.rollcall.call", chinese),
                chinese ? ChineseNumber(call) : call.ToString());

            if (sequence.HasLeftCrowd)
                return new M00RollCallBeat(call, spoken,
                    Copy("m00.rollcall.guidance.left_crowd", chinese),
                    NoChoices, null, false);

            if (!sequence.IsAwaitingResponse)
                return new M00RollCallBeat(call, spoken,
                    Copy("m00.rollcall.guidance.unanswered", chinese),
                    NoChoices, null, false);

            return new M00RollCallBeat(call, spoken,
                Copy("m00.rollcall.guidance.respond", chinese),
                new[]
                {
                    Copy("m00.rollcall.choice.answer", chinese),
                    Copy("m00.rollcall.choice.silent", chinese),
                    Copy("m00.rollcall.choice.leave", chinese)
                },
                null, false);
        }

        private static string ChineseNumber(int call)
        {
            switch (call)
            {
                case 1: return "一";
                case 2: return "二";
                case 3: return "三";
                default: throw new ArgumentOutOfRangeException(nameof(call));
            }
        }
    }
}
