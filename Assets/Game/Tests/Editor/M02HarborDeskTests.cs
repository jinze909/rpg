using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M02HarborDeskTests
    {
        [Test]
        public void M01PublicIntentDoesNotStampOfficialRegistrationByItself()
        {
            var desk = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            Assert.That(desk.LivingRegistryStamped, Is.False);
            Assert.That(desk.CanPresentLivingPapers, Is.True);
            desk.Begin();
            Assert.That(desk.LivingRegistryStamped, Is.False);
            Assert.That(M02HarborDeskDialogue.Introduction(desk, true), Does.Contain("镜湾赎人文书"));
            Assert.That(M02HarborDeskDialogue.Introduction(desk, false), Does.Contain("bonded laborers"));
            desk.Act(M02HarborDeskAction.PresentLivingRegistration);
            Assert.That(desk.LivingRegistryStamped, Is.True);
            Assert.That(desk.CanPresentLivingPapers, Is.False);
            var outcome = desk.Finish();
            Assert.That(outcome.OfficialShipOffered, Is.True);
        }

        [Test]
        public void WithoutPublicChoiceOfficialRegistrationIsNotGranted()
        {
            // Keep all three historical paths covered under one exact test
            // identity accepted by the P0 NUnit manifest.
            foreach (M01PensionChoice prior in new[]
            {
                M01PensionChoice.KeepIdentityUnregistered,
                M01PensionChoice.RequestMissingReturnReview,
                M01PensionChoice.LeaveWithoutDecision
            })
            {
                var desk = new M02HarborDesk(prior);
                desk.Begin();
                string chinese = M02HarborDeskDialogue.Introduction(desk, true);
                string english = M02HarborDeskDialogue.Introduction(desk, false);
                Assert.That(chinese, Does.Contain("镜湾赎人文书").And.Contain("债工")
                    .And.Contain("监察船").And.Contain("私人押运队"));
                Assert.That(english, Does.Contain("ransom warrant from Jingwan")
                    .And.Contain("bonded laborers").And.Contain("inspection ship")
                    .And.Contain("cannot command private escorts").And.Contain("Yi Lei of Jingwan").And.Not.Contain("Ilei")
                    .And.Not.Contain("Mirror Bay"));
                Assert.That(desk.TransferAssistanceAccepted, Is.False,
                    "Reading the warrant is not agreeing to check the transfer list.");
                Assert.That(desk.QiQueDebtDiscovered, Is.False,
                    "The warrant does not expose Qi Que's debt.");
                if (prior == M01PensionChoice.KeepIdentityUnregistered)
                {
                    Assert.That(chinese, Does.Contain("暂不登记").And.Not.Contain("申请我可以先收"));
                    Assert.That(english, Does.Contain("stay off the register").And.Not.Contain("file a missing-return"));
                }
                else
                {
                    Assert.That(chinese, Does.Contain("申请我可以先收").And.Contain("盖了印，船坞也认"));
                    Assert.That(english, Does.Contain("file a missing-return").And.Contain("the dock will take it"));
                }
                Assert.That(desk.CanPresentLivingPapers, Is.False, "prior: " + prior);
                Assert.Throws<InvalidOperationException>(() =>
                    desk.Act(M02HarborDeskAction.PresentLivingRegistration), "prior: " + prior);
                Assert.That(desk.Finish().OfficialShipOffered, Is.False, "prior: " + prior);
            }
        }

        [Test]
        public void DebtIsDiscoveredOnlyWhenPlayerAsksAboutQiQueShip()
        {
            var desk = new M02HarborDesk(M01PensionChoice.LeaveWithoutDecision);
            desk.Begin();
            desk.Act(M02HarborDeskAction.AskAboutLuJunEscort);
            Assert.That(desk.QiQueDebtDiscovered, Is.False);
            Assert.That(desk.Act(M02HarborDeskAction.AskAboutQiQueShip), Is.True);
            Assert.That(desk.Act(M02HarborDeskAction.AskAboutQiQueShip), Is.False);
            Assert.That(desk.Finish().QiQueDebtDiscovered, Is.True);
            Assert.That(M02HarborDeskDialogue.Result(
                M02HarborDeskAction.AskAboutQiQueShip, true), Does.Contain("下个月初五"));
        }

        [Test]
        public void TransferAssistanceDoesNotAutomaticallyApproveMissingReturn()
        {
            var desk = new M02HarborDesk(M01PensionChoice.RequestMissingReturnReview);
            desk.Begin();
            desk.Act(M02HarborDeskAction.AssistTransferList);
            var result = desk.Finish();
            Assert.That(result.TransferAssistanceAccepted, Is.True);
            Assert.That(result.LivingRegistryStamped, Is.False);
            Assert.That(result.OfficialShipOffered, Is.False);
            // Han Qiao makes checking the list a condition, never an approval.
            Assert.That(M02HarborDeskDialogue.Result(
                M02HarborDeskAction.AssistTransferList, false),
                Does.Contain("Yi Lei can open a landing window").And.Contain("Check it right")
                    .And.Not.Contain("Ilei").And.Not.Contain("approve").And.Not.Contain("stamp"));
            Assert.That(M02HarborDeskDialogue.Result(
                M02HarborDeskAction.AssistTransferList, true),
                Does.Contain("核得准").And.Not.Contain("批准").And.Not.Contain("盖印"));
        }

        [Test]
        public void SkippingAllOptionalDialogueLeavesNoInventedFacts()
        {
            var desk = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            desk.Begin();
            var result = desk.Finish();
            Assert.That(result.LivingRegistryStamped, Is.False);
            Assert.That(result.QiQueDebtDiscovered, Is.False);
            Assert.That(result.TransferAssistanceAccepted, Is.False);
        }

        [Test]
        public void OfficialDockFactRejectsUnstampedM01IntentAndAcceptsOnlyAnM02Stamp()
        {
            var undecided = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            undecided.Begin();
            var unstamped = undecided.Finish();
            Assert.That(unstamped.OfficialShipOffered, Is.False);
            Assert.Throws<InvalidOperationException>(() =>
                M02OfficialDockFacts.TryRecordLivingRegistration(unstamped));
            Assert.Throws<ArgumentNullException>(() =>
                M02OfficialDockFacts.TryRecordLivingRegistration(null));

            var stampedDesk = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            stampedDesk.Begin();
            stampedDesk.Act(M02HarborDeskAction.PresentLivingRegistration);
            var stamped = stampedDesk.Finish();
            Assert.That(stamped.OfficialShipOffered, Is.True);
            Assert.That(M02OfficialDockFacts.IsEffective(stamped.LivingRegistryStamped, false),
                Is.True);
        }

        [Test]
        public void OfficialDockAllowsEitherRecordedApprovalButNeverJustAnApplication()
        {
            Assert.That(M02OfficialDockFacts.IsEffective(false, false), Is.False);
            Assert.That(M02OfficialDockFacts.IsEffective(true, false), Is.True);
            Assert.That(M02OfficialDockFacts.IsEffective(false, true), Is.True);
            Assert.That(M02OfficialDockFacts.IsEffective(true, true), Is.True);

            var missingReturn = new M02MissingReturnReview(
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.CleanCableCut, false);
            missingReturn.Begin();
            missingReturn.Request();
            var unapproved = missingReturn.Leave();
            Assert.That(unapproved.Approved, Is.False);
            Assert.That(M02OfficialDockFacts.IsEffective(false, unapproved.Approved),
                Is.False, "An unapproved missing-return application cannot unlock the official dock.");
        }

        [Test]
        public void InvalidActionsAndCompletedSessionCannotMutateHistory()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new M02HarborDesk((M01PensionChoice)99));
            var desk = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            Assert.Throws<InvalidOperationException>(() =>
                desk.Act(M02HarborDeskAction.AskAboutQiQueShip));
            desk.Begin();
            Assert.Throws<InvalidOperationException>(() => desk.Begin());
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                desk.Act((M02HarborDeskAction)99));
            desk.Finish();
            Assert.Throws<InvalidOperationException>(() =>
                desk.Act(M02HarborDeskAction.PresentLivingRegistration));
            Assert.Throws<InvalidOperationException>(() => desk.Finish());
        }
    }
}
