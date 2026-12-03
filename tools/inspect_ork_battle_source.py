#!/usr/bin/env python3
"""Inspect the vendored ORK 3 source for the exact battle factory contract."""

from pathlib import Path
import zipfile

PROJECT = Path(__file__).resolve().parents[1]
ARCHIVE = PROJECT / "Assets/Gaming Is Love/Makinom 2/ORK_Source_Code.zip"
TARGETS = ("BattleComponent.cs", "BaseBattleComponent.cs", "Group.cs", "AddCombatant.cs")
METHODS = ("CreateBattle(", "StartGroups(", "StartBattle(", "DoStartSetup(", "Join(", "SetLeader(", "GetBattleComponent(")


def main():
    with zipfile.ZipFile(ARCHIVE) as archive:
        names = [name for name in archive.namelist()
                 if Path(name).name in TARGETS and not name.endswith("/")]
        if not names:
            raise SystemExit("ORK source archive contains no battle component source.")
        print("ORK source files:")
        for name in names:
            print(f"- {name}")
        for name in names:
            source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for method in METHODS:
                hits = [index for index, line in enumerate(source) if method in line]
                for index in hits[:2]:
                    start = max(0, index - 8)
                    end = min(len(source), index + (125 if method == "CreateBattle(" else 70))
                    print(f"\n--- {name}: {method} (lines {start + 1}-{end}) ---")
                    for line_number in range(start, end):
                        print(f"{line_number + 1:5}: {source[line_number]}")



def inspect_battle_system_selection():
    """Print the exact ORK 3.22 BattleSystemSelection declaration and members."""
    with zipfile.ZipFile(ARCHIVE) as archive:
        matches = []
        for name in archive.namelist():
            if not name.endswith(".cs"):
                continue
            source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for index, line in enumerate(source):
                if "class BattleSystemSelection" in line or "struct BattleSystemSelection" in line:
                    matches.append((name, source, index))
        if not matches:
            print("\\nBattleSystemSelection declaration not found; matching references:")
            for name in archive.namelist():
                if not name.endswith(".cs"):
                    continue
                source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
                for index, line in enumerate(source):
                    if "BattleSystemSelection" in line:
                        print(f"{name}:{index + 1}: {line.strip()}")
        for name, source, index in matches:
            start = max(0, index - 12)
            end = min(len(source), index + 260)
            print(f"\\n--- {name}: BattleSystemSelection declaration (lines {start + 1}-{end}) ---")
            for line_number in range(start, end):
                print(f"{line_number + 1:5}: {source[line_number]}")



def inspect_ork_battle_types():
    """Print the exact battle runtime and asset type declarations used by ORK."""
    declarations = (
        "class BattleSystem:",
        "class BattleSystemAsset:",
        "class TurnBasedBattleSystem:",
        "class AssetSelection",
    )
    with zipfile.ZipFile(ARCHIVE) as archive:
        for declaration in declarations:
            matches = []
            for name in archive.namelist():
                if not name.endswith(".cs"):
                    continue
                source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
                for index, line in enumerate(source):
                    if declaration in line:
                        matches.append((name, source, index))
            for name, source, index in matches[:2]:
                start = max(0, index - 8)
                end = min(len(source), index + 150)
                print(f"\\n--- {name}: {declaration} (lines {start + 1}-{end}) ---")
                for line_number in range(start, end):
                    print(f"{line_number + 1:5}: {source[line_number]}")



def inspect_battle_end_lifecycle():
    """Expose the installed ORK 3 battle teardown contract in the Unity CI log."""
    targets = {"Battle.cs", "ControlHandler.cs", "BattleComponent.cs"}
    needles = ("ClearBattle(", "EndBattle(", "bool InBattle", " InBattle =>")
    printed = 0
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in archive.namelist():
            if Path(name).name not in targets or not name.endswith(".cs"):
                continue
            source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for index, line in enumerate(source):
                if not any(needle in line for needle in needles):
                    continue
                if printed >= 14:
                    return
                printed += 1
                start, end = max(0, index - 5), min(len(source), index + 32)
                print(f"\\n--- ORK battle lifecycle: {name}:{index + 1} ---")
                for line_no in range(start, end):
                    print(f"{line_no + 1:5}: {source[line_no]}")



def inspect_combatant_action_contract():
    """Audit the installed ORK player-choice API without dumping licensed source bodies."""
    classes = (
        "class CombatantAbilities", "class CombatantActions",
        "class AbilityShortcut", "class AbilityAction", "class BaseAction",
        "class ActiveAbility", "class BattleAction", "class CombatantAction",
    )
    methods = (
        "GetCurrentBaseAttack(", "StartAction(", "UseAbility(",
        "Use(", "Choose(", "Select(", "SetTarget(", "SetTargets(",
        "GetAbility(", "AddAction(", "Execute(", "Activate(",
    )
    found_classes = set()
    method_signatures = 0
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            if not name.endswith(".cs"):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            declared = [(number, line.strip()) for number, line in enumerate(lines, 1)
                        if any(marker in line for marker in classes)]
            if not declared:
                continue
            for number, line in declared[:5]:
                found_classes.add(line)
                print(f"ORK_ACTION_TYPE {Path(name).name}:{number}: {line[:240]}")
            printed_here = 0
            for number, line in enumerate(lines, 1):
                signature = line.strip()
                if not signature.startswith(("public ", "internal ", "protected ")):
                    continue
                if not any(marker in signature for marker in methods):
                    continue
                # Only publish declaration lines: never dump implementation bodies
                # from the user's licensed ORK source archive into public CI logs.
                print(f"ORK_ACTION_SIGNATURE {Path(name).name}:{number}: {signature[:240]}")
                printed_here += 1
                method_signatures += 1
                if printed_here == 18 or method_signatures == 90:
                    break
            if method_signatures == 90:
                break
    if not found_classes:
        raise RuntimeError("Frozen ORK archive is missing expected action classes")
    print(f"ORK_ACTION_AUDIT_OK classes={len(found_classes)} signatures={method_signatures}")



def inspect_ability_selection_predicates():
    """Summarize ORK's attack eligibility guards without publishing licensed code."""
    import re

    targets = {
        "AbilityShortcut.cs": ("CanUse", "CanChoose"),
        "ActiveAbility.cs": ("CanUse", "CanChoose"),
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            basename = Path(name).name
            if basename not in targets or not name.endswith(".cs"):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for method in targets[basename]:
                starts = [
                    index for index, line in enumerate(lines)
                    if re.search(r"\b(?:public|protected)\s+(?:override\s+)?bool\s+" +
                                 method + r"\s*\(", line)
                ]
                for start in starts[:1]:
                    # Balance braces from the declaration to the method end.
                    depth, entered, body = 0, False, []
                    for line in lines[start:]:
                        depth += line.count("{") - line.count("}")
                        if "{" in line:
                            entered = True
                        body.append(line)
                        if entered and depth == 0:
                            break
                    content = "\n".join(body)
                    guard_calls = sorted(set(re.findall(
                        r"\b((?:Can|Check|Has|Is|Get|Try)[A-Z][A-Za-z0-9_]*)\s*\(",
                        content)))
                    guard_symbols = sorted(set(re.findall(
                        r"\b(?:user|ability|settings|action|combatant|status|costs|time|battle)"
                        r"\.[A-Za-z_][A-Za-z_0-9]*", content)))
                    print(
                        "ORK_ATTACK_ELIGIBILITY " + basename + "." + method +
                        " negative_exits=" + str(len(re.findall(r"\breturn\s+false\s*;", content))) +
                        " predicate_calls=" + ",".join(guard_calls[:36]) +
                        " observed_members=" + ",".join(guard_symbols[:50])
                    )



def inspect_attack_guard_flow():
    """Report short conditional guard expressions, not ORK implementation bodies."""
    import re

    wanted = {
        "AbilityShortcut.cs": ("CanUse", "CanChoose", "GetSelectedData", "GetActiveLevel"),
        "ActiveAbility.cs": ("CanUse", "CanChoose"),
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            basename = Path(name).name
            if basename not in wanted or not name.endswith(".cs"):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for method in wanted[basename]:
                found = [i for i, line in enumerate(lines)
                         if re.search(r"\b(?:public|protected|private|internal)\s+"
                                      r"(?:override\s+|virtual\s+|static\s+)*"
                                      r"(?:bool|[A-Za-z_][A-Za-z_0-9<>]*)\s+"
                                      + method + r"\s*\(", line)]
                for start in found[:1]:
                    depth = 0
                    entered = False
                    guards = []
                    for line in lines[start:]:
                        depth += line.count("{") - line.count("}")
                        if "{" in line:
                            entered = True
                        trimmed = line.strip().split("//", 1)[0].strip()
                        if re.match(r"^(?:if\s*\(|else\s+if\s*\(|return\s+)", trimmed):
                            # Print only concise control-flow guards and exits,
                            # never the neighboring proprietary method body.
                            guards.append(trimmed[:200])
                        if entered and depth == 0:
                            break
                    print("ORK_ATTACK_GUARD_FLOW " + basename + "." + method +
                          " " + repr(guards[:24]))



def inspect_attack_return_dependencies():
    """List ORK attack guard dependencies, without publishing source expressions."""
    import re
    targets = {"ActiveAbility.cs": ("CanUse", "CanChoose")}
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            filename = Path(name).name
            if filename not in targets or not name.endswith(".cs"):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            for method in targets[filename]:
                for index, line in enumerate(lines):
                    if not re.search(r"\bpublic\s+bool\s+" + method + r"\s*\(", line):
                        continue
                    # The installed ORK 3.22 method has a multi-line return.
                    # Report only its referenced API members and predicates,
                    # not any proprietary implementation lines.
                    end = min(index + 130, len(lines))
                    body = "\n".join(lines[index:end])
                    match = re.search(
                        r"return\s+!user\.Actions\.BlockActionUse\b(.*?);",
                        body, flags=re.DOTALL)
                    if match:
                        expr = match.group(1)
                        members = sorted(set(re.findall(
                            r"\b(?:[A-Za-z_][A-Za-z_0-9]*\.)+"
                            r"[A-Za-z_][A-Za-z_0-9]*", expr)))
                        predicates = sorted(set(re.findall(
                            r"\b(?:Can|Is|Check|Has|Get)[A-Z][A-Za-z_0-9]*(?=\s*\()", expr)))
                        print("ORK_ATTACK_GUARD_DEPENDENCIES " + method +
                              " members=" + ",".join(members[:72]) +
                              " predicates=" + ",".join(predicates[:72]))
                    break



def inspect_ork_damage_data_contract():
    """List fields/classes for a real ORK ability status change, not source bodies."""
    import re

    basenames = {
        "ActiveAbility.cs", "AbilityLevel.cs", "TargetChanges.cs", "TargetChange.cs",
        "StatusChange.cs", "StatusChangeValue.cs", "StatusValueChange.cs",
        "StatusChangeSettings.cs", "Ability.cs", "ActionSettings.cs",
        "StatusValueChangeSetting.cs", "StatusChangeType.cs",
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            basename = Path(name).name
            if not name.endswith(".cs"):
                continue
            if basename not in basenames and not (
                "TargetChange" in basename or "StatusValueChange" in basename
            ):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            classes = [re.sub(r"\s+", " ", line.strip())[:180]
                       for line in lines
                       if re.match(r"^\s*(?:public|internal)\s+"
                                   r"(?:(?:partial|sealed|abstract)\s+)?"
                                   r"(?:class|struct|enum)\s+", line)]
            declarations = [re.sub(r"\s+", " ", line.strip())[:190]
                            for line in lines
                            if re.match(r"^\s*public\s+"
                                        r"(?!class\b|struct\b|enum\b)"
                                        r"(?!override\b)"
                                        r"[A-Za-z0-9_<>,?.\[\] ]+\s+"
                                        r"[A-Za-z_][A-Za-z0-9_]*\s*(?:=|;|\{)", line)]
            print("ORK_DAMAGE_DATA_API " + basename +
                  " types=" + repr(classes[:10]) +
                  " fields=" + repr(declarations[:55]))

def inspect_exact_attack_damage_configuration():
    """Report type declarations needed to finish the real ORK attack payload.

    The public API shapes are sufficient; no vendor method bodies are logged.
    """
    import re

    targets = {
        "TargetStatusChange.cs", "StatusValueStatusChangeType.cs",
        "StatusValueChange.cs", "FloatValue.cs", "AssetSelection.cs",
        "StatusValueAsset.cs", "SimpleOperator.cs", "ValueSetter.cs",
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            filename = Path(name).name
            if filename not in targets:
                continue
            source = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            declarations = [
                line.strip()[:230] for line in source
                if re.match(r"^\s*public\s+", line)
                and (" class " in line or " enum " in line or " struct " in line
                     or "=" in line or line.strip().endswith(";")
                     or "(" in line)
            ]
            print("ORK_DAMAGE_SHAPE " + filename +
                  " declarations=" + repr(declarations[:65]))


def inspect_attack_execution_pipeline():
    """Read-only, public-signature audit: why an accepted attack can skip damage.

    Avoid writing or displaying vendor source bodies, private symbols and assets.
    """
    import re

    targets = {
        "BattleAnimationSetting.cs", "BattleAnimation.cs",
        "AbilityAction.cs", "BaseAction.cs",
        "BattleSystemActionSchematicsSettings.cs",
        "ActionCalculationSchematicSettings.cs",
        "TargetStatusChange.cs", "StatusChange.cs",
        "StatusValueStatusChangeType.cs",
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for name in sorted(archive.namelist()):
            basename = Path(name).name
            if basename not in targets or not name.endswith(".cs"):
                continue
            lines = archive.read(name).decode("utf-8-sig", errors="replace").splitlines()
            public_api = []
            for number, line in enumerate(lines, 1):
                signature = re.sub(r"\\s+", " ", line.strip())
                if not signature.startswith("public "):
                    continue
                if re.search(r"\\b(class|enum|struct)\\b", signature) or (
                    "(" in signature and not signature.startswith("public if ")
                ) or ("=" in signature) or signature.endswith(";"):
                    public_api.append(f"{number}:{signature[:165]}")
            print(f"ORK_ATTACK_EXEC_API {basename} " +
                  " || ".join(public_api[:85]))
            if basename in ("AbilityAction.cs", "BaseAction.cs"):
                for number, line in enumerate(lines, 1):
                    if not any(term in line for term in (
                        "targetChange", "CalculateAction(", "CalculateTarget(",
                        "StartSchematic(", "battleAnimation", "targetCalculationSchematics",
                    )):
                        continue
                    nearby = [re.sub(r"\\s+", " ", entry.strip())[:135]
                              for entry in lines[max(0, number-9):number]
                              if re.match(r"\\s*(public|private|protected|internal)\\s", entry)]
                    print(f"ORK_ATTACK_EXEC_CALL_SITE {basename}:{number} " +
                          "nearby_signature=" + (nearby[-1] if nearby else "not nearby") +
                          " token_category=" + ("target-status" if "targetChange" in line
                                               else "calculation-or-animation"))


def inspect_attack_orchestration_contract():
    """Expose framework-owned action lifecycle names, never licensed method bodies."""
    import re
    sought = {
        "CombatantActions.cs": ("GetCurrent", "GetAction", "AddAction", "Action", "Perform", "Start"),
        "AbilityShortcut.cs": ("Use",),
        "ActiveAbility.cs": ("Use",),
        "BaseAction.cs": ("PerformAction", "CalculateSimple", "SetActionFinished"),
        "AbilityAction.cs": ("Calculate", "ActionAdded"),
        "BattleActionHandler.cs": ("Perform", "Action", "Calculate"),
    }
    with zipfile.ZipFile(ARCHIVE) as archive:
        for filename, patterns in sought.items():
            found = [n for n in archive.namelist() if Path(n).name == filename]
            if not found:
                print("ORK_ATTACK_LIFECYCLE_MISSING " + filename)
                continue
            lines = archive.read(found[0]).decode("utf-8-sig", errors="replace").splitlines()
            if filename == "CombatantActions.cs":
                for number, line in enumerate(lines, 1):
                    stripped = line.strip()
                    if stripped.startswith("public ") and any(
                        marker.lower() in stripped.lower() for marker in patterns
                    ):
                        print(f"ORK_COMBATANT_ACTION_API {filename}:{number} {stripped[:195]}")
            signatures = []
            for index, line in enumerate(lines):
                normalized = re.sub(r"\\s+", " ", line.strip())
                if not re.match(r"^(?:public|protected|private|internal)\\s", normalized):
                    continue
                if not any(re.search(r"\\b" + marker + r"\\s*\\(", normalized)
                           for marker in patterns if marker != "Action"):
                    continue
                if "(" not in normalized:
                    continue
                signatures.append((index, normalized[:180]))
            for index, signature in signatures[:14]:
                depth, begun, body = 0, False, []
                for line in lines[index:index + 220]:
                    depth += line.count("{") - line.count("}")
                    if "{" in line:
                        begun = True
                    body.append(line)
                    if begun and depth == 0:
                        break
                source = "\\n".join(body)
                calls = re.findall(r"(?<![A-Za-z0-9_])([A-Za-z_][A-Za-z_0-9]*)\\s*\\(", source)
                relevant = [name for name in dict.fromkeys(calls)
                            if name in ("Calculate", "CalculateSimple", "Use", "PerformAction",
                                        "Perform", "Start", "ActionAdded", "UseAbility",
                                        "PlayAction", "GetBattleAnimation", "GetActiveLevel",
                                        "AddAction", "CreateAbility", "ConsumeCosts",
                                        "UseTarget", "UseStatus", "SetActionFinished",
                                        "StartSchematic", "PlaySchematic")]
                print(f"ORK_ATTACK_LIFECYCLE {filename}:{index+1} {signature} calls=" +
                      ",".join(relevant) + " branches=" + str(len(re.findall(
                          r"\\b(?:if|switch)\\s*\\(", source))))


def inspect_s00_death_cleanup_contract():
    """Report API symbols and receiver chains, not vendor implementation bodies."""
    import re

    target_files = {
        "AddCombatant.cs", "AddCombatantSettings.cs", "Battle.cs", "Combatant.cs",
        "CombatantAccessHandler.cs", "CombatantObject.cs", "CombatantSettings.cs",
        "CombatantStatus.cs", "DeathSettings.cs", "CombatantDeathSettings.cs",
        "UnityDestroySetting.cs", "UnityWrapper.cs",
    }
    selected = re.compile(
        r"addCombatantSettings|keepPrefab|removeFromBattle|deathSettings|"
        r"DestroyPrefab|GetDeath|SetGameObject|HasDied|DestroyOnDeath|"
        r"\.transform\.root|\.transform\.parent", re.IGNORECASE)
    access = re.compile(r"\b(public|internal|protected)\s+[^;={}]+")
    symbols = re.compile(r"[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*")
    reports = []
    for path in (ARCHIVE, ARCHIVE.with_name("Makinom_Source_Code.zip")):
        with zipfile.ZipFile(path) as archive:
            for name in sorted(archive.namelist()):
                fname = Path(name).name
                if fname not in target_files:
                    continue
                source = archive.read(name).decode("utf-8-sig", errors="replace")
                seen = set()
                for line in source.splitlines():
                    if not selected.search(line) or line.lstrip().startswith(("//", "*")):
                        continue
                    declaration = access.match(line.strip())
                    if declaration:
                        report = "API " + declaration.group(0).strip()[:170]
                    else:
                        pointers = [item for item in symbols.findall(line) if selected.search(item)]
                        qualified = [item for item in symbols.findall(line)
                                     if "." in item and len(item.split(".")) <= 6]
                        report = "members " + ", ".join(dict.fromkeys(pointers + qualified))
                    if report not in seen:
                        seen.add(report)
                        reports.append(fname + ": " + report)
                    if len(seen) >= 24:
                        break
    output = PROJECT / "artifacts/p0/ork-s00-death-contract.txt"
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text("\n".join(reports) + "\n", encoding="utf-8")
    print(f"Recorded {len(reports)} S00 ORK death-cleanup API observations.")


if __name__ == "__main__":
    main()
    inspect_battle_system_selection()
    inspect_ork_battle_types()
    inspect_battle_end_lifecycle()
    inspect_combatant_action_contract()
    inspect_ability_selection_predicates()
    inspect_attack_guard_flow()
    inspect_attack_return_dependencies()
    inspect_ork_damage_data_contract()
    inspect_exact_attack_damage_configuration()
    inspect_attack_execution_pipeline()
    inspect_attack_orchestration_contract()
    inspect_s00_death_cleanup_contract()
