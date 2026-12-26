using System;
using System.Collections.Generic;

namespace Rpg.Runtime
{
    /// <summary>
    /// SCENE_SCRIPT_M15 五: every name cut into the stele belongs to someone
    /// who came back, was verified, and pressed a thumbprint to the list.
    /// Read-only: who could be asked is worked out from what earlier chapters
    /// saved, and only people the player really brought home count. Whether
    /// the player went round and asked is this visit's own evidence
    /// (M15HomecomingArrival); the roll call then saves the count.
    /// </summary>
    public readonly struct M15SteleConsent
    {
        public const string HeadingKey = "m15.names.heading";
        public const string QuestionKey = "m15.names.question";
        public const string AskKey = "m15.names.ask";
        public const string NotNowKey = "m15.names.not_now";
        public const string DoneKey = "m15.names.done";
        public const string FirstManKey = "m15.names.first_man";
        public const string ChenYanKey = "m15.names.chen_yan";
        public const string DingYueKey = "m15.names.ding_yue";
        public const string ThirdSquadKey = "m15.names.third_squad";
        private const int ThirdSquadPeople = 12;

        private M15SteleConsent(bool firstMan, bool chenYan, bool dingYue, bool thirdSquad)
        {
            FirstMan = firstMan;
            ChenYan = chenYan;
            DingYue = dingYue;
            ThirdSquad = thirdSquad;
        }

        /// <summary>The man in worn clothes who took back the first ticket in the Huilan square (route A).</summary>
        public bool FirstMan { get; }
        /// <summary>RC-01: restored to the living under his own name. A man given a new name keeps the old one private.</summary>
        public bool ChenYan { get; }
        /// <summary>RC-04: brought ashore from the reef.</summary>
        public bool DingYue { get; }
        /// <summary>RC-05: pardoned, all twelve came down the mountain.</summary>
        public bool ThirdSquad { get; }

        public int Count => (FirstMan ? 1 : 0) + (ChenYan ? 1 : 0) + (DingYue ? 1 : 0) +
            (ThirdSquad ? ThirdSquadPeople : 0);

        public static M15SteleConsent Read(Func<string, int> read)
        {
            if (read == null)
                return default;
            return new M15SteleConsent(
                M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? m14) && m14.HasValue &&
                    m14.Value.ExecutedRoute == M13ApproachRoute.RouteASupervisedCivilian &&
                    m14.Value.VerifiedDepartingCount > 0,
                M15FinalRollCallSession.ReadChenYanOutcome(read) == RC01ChenYanOutcome.RestoreLivingName,
                M15FinalRollCallSession.ReadDingYueResolution(read) == RC04Resolution.BringDingYueBack,
                M15FinalRollCallSession.ReadThirdSquad(read)?.Resolution == RC05Resolution.CivilianPardon);
        }

        /// <summary>One line per person or squad who pressed a thumbprint, in the order asked.</summary>
        public string[] LineKeys()
        {
            var keys = new List<string>();
            if (FirstMan) keys.Add(FirstManKey);
            if (ChenYan) keys.Add(ChenYanKey);
            if (DingYue) keys.Add(DingYueKey);
            if (ThirdSquad) keys.Add(ThirdSquadKey);
            return keys.ToArray();
        }
    }
}
