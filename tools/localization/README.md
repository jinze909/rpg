# UI localization preflight

Counted collision means two different keys claim the same Unity StringTable ID,
or the same key claims different IDs. Inspect the exact candidates before
merging independently generated tables.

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
