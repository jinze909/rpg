using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class EchoWellSignalKeysTests
    {
        [Test]
        public void RetryResetKeysIncludeSignalKeyWithNoDuplicatesOrEntryKeys()
        {
            var seen = new HashSet<string>();
            foreach (string key in EchoWellSignalKeys.RetryResetKeys)
            {
                Assert.That(string.IsNullOrWhiteSpace(key), Is.False);
                Assert.That(seen.Add(key), Is.True, "Duplicate retry reset key: " + key);
            }

            Assert.That(seen, Does.Contain(EchoWellSignalKeys.SignalKey));
            Assert.That(seen, Does.Not.Contain(EchoWellSignalKeys.EntryOutcomeKey));
            Assert.That(seen, Does.Not.Contain(EchoWellSignalKeys.EntryOutcomeRecordedKey));
            Assert.That(seen, Does.Not.Contain(EchoWellSignalKeys.EntryCartKitKey));
            Assert.That(seen, Does.Not.Contain(EchoWellSignalKeys.EntrySafeRouteKey));
            Assert.That(seen, Does.Not.Contain(EchoWellSignalKeys.EntryBeastContactsKey));
        }

        [Test]
        public void SignalKeyConstantsHaveUniqueMakinomIdsWithoutAliases()
        {
            FieldInfo[] fields = typeof(EchoWellSignalKeys).GetFields(
                BindingFlags.Public | BindingFlags.Static);
            var ids = new HashSet<string>();
            foreach (FieldInfo field in fields)
            {
                if (!field.IsLiteral || field.FieldType != typeof(string))
                    continue;
                string value = (string)field.GetRawConstantValue();
                Assert.That(ids.Add(value), Is.True,
                    "Duplicate alias constant found on EchoWellSignalKeys: " + field.Name);
            }
        }
    }
}
