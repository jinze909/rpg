# UI localization preflight

Counted collision means two different keys claim the same Unity StringTable ID,
or the same key claims different IDs. Inspect the exact candidates before
merging independently generated tables.

`add_ui_strings.py` keeps all IDs already in the shared table. For an
unseen key it derives a positive 53-bit ID from the exact, case-sensitive key
in the Return UI table namespace. Taking the same key to two branches gives
the same ID; distinct keys no longer compete for a branch-local next number.
A collision stops before modifying any table instead of guessing another ID.
This does not repair IDs already assigned on existing branches; the preflight
below still matters, including for bilingual content disagreements. Do not
regenerate the already assigned IDs just to adopt this allocator.

```sh
python3 tools/localization/check_candidate_ids.py \
  --base "$DEV_SHA" \
  --candidate quay="$QUAY_SHA" \
  --candidate office="$OFFICE_SHA"
```

Use full local commit SHAs. Fetching and changing Git refs is outside this
command. When a shallow checkout cannot resolve the common ancestor, deepen
its history and rerun; missing history never means there are no conflicts. It
compares each candidate with its own merge base, then checks
new or reassigned entries against current main and other candidates. An
ancestor of another supplied candidate is reported under covered_by, but its
superseded IDs are not compared separately. Pass only the older SHA to check
landing it by itself. Independent candidates and current main are still checked;
missing translations on new keys and conflicting new bilingual values are reported
rather than silently overwritten.
The existing fallback-only diagnostic entry is not a new-key error.

Exit 0 means no conflicts were found, 1 means the JSON report contains a
conflict, and 2 means the inputs could not be checked. This does not check
Unity import, player-visible translations, or readiness to merge.
