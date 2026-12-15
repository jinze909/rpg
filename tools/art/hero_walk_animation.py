"""Generate the hero's four-direction Animator (M4) from the walk sheet.

Six AnimationClips (down/up/side x idle/walk) swap the SpriteRenderer
sprite through the imported hero_walk sprites, and one AnimatorController
picks a state from two parameters: Facing (int: 0 down, 1 up, 2 side)
and Moving (bool). GUIDs and file IDs are derived from names, so the
output is byte-stable; sprite file IDs come from unity_sprite_meta.py.

usage: python3 tools/art/hero_walk_animation.py
"""
import hashlib
import json
from pathlib import Path

from unity_sprite_meta import internal_id

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/World/Characters"
CLIPS = OUT / "HeroClips"
FPS = 8
DIRECTIONS = [("down", 0), ("up", 1), ("side", 2)]


def guid(name: str) -> str:
    return hashlib.md5(("rpg-hero-anim:" + name).encode()).hexdigest()


def local_id(name: str) -> int:
    value = int.from_bytes(hashlib.sha1(("rpg-hero-anim-obj:" + name).encode()).digest()[:8], "little", signed=True)
    return value if value not in (0, 9100000) else 3


def sheet_guid() -> str:
    for line in (OUT / "hero_walk.png.meta").read_text().splitlines():
        if line.startswith("guid: "):
            return line.split()[1]
    raise SystemExit("hero_walk.png.meta has no guid")


def clip(name: str, frames, sheet: str) -> str:
    keys = []
    for i, sprite in enumerate(frames):
        keys += [f"    - time: {i / FPS:g}",
                 f"      value: {{fileID: {internal_id(sprite)}, guid: {sheet}, type: 3}}"]
    mapping = [f"    - {{fileID: {internal_id(sprite)}, guid: {sheet}, type: 3}}" for sprite in frames]
    stop = len(frames) / FPS
    return "\n".join([
        "%YAML 1.1",
        "%TAG !u! tag:unity3d.com,2011:",
        "--- !u!74 &7400000",
        "AnimationClip:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        f"  m_Name: {name}",
        "  serializedVersion: 8",
        "  m_Legacy: 0",
        "  m_Compressed: 0",
        "  m_UseHighQualityCurve: 1",
        "  m_RotationCurves: []",
        "  m_CompressedRotationCurves: []",
        "  m_EulerCurves: []",
        "  m_PositionCurves: []",
        "  m_ScaleCurves: []",
        "  m_FloatCurves: []",
        "  m_PPtrCurves:",
        "  - curve:",
        *keys,
        "    attribute: m_Sprite",
        "    path: ",
        "    classID: 212",
        "    script: {fileID: 0}",
        "    flags: 2",
        f"  m_SampleRate: {FPS}",
        "  m_WrapMode: 0",
        "  m_Bounds:",
        "    m_Center: {x: 0, y: 0, z: 0}",
        "    m_Extent: {x: 0, y: 0, z: 0}",
        "  m_ClipBindingConstant:",
        "    genericBindings:",
        "    - serializedVersion: 2",
        "      path: 0",
        "      attribute: 0",
        "      script: {fileID: 0}",
        "      typeID: 212",
        "      customType: 23",
        "      isPPtrCurve: 1",
        "      isIntCurve: 0",
        "      isSerializeReferenceCurve: 0",
        "    pptrCurveMapping:",
        *mapping,
        "  m_AnimationClipSettings:",
        "    serializedVersion: 2",
        "    m_AdditiveReferencePoseClip: {fileID: 0}",
        "    m_AdditiveReferencePoseTime: 0",
        "    m_StartTime: 0",
        f"    m_StopTime: {stop:g}",
        "    m_OrientationOffsetY: 0",
        "    m_Level: 0",
        "    m_CycleOffset: 0",
        "    m_HasAdditiveReferencePose: 0",
        "    m_LoopTime: 1",
        "    m_LoopBlend: 0",
        "    m_LoopBlendOrientation: 0",
        "    m_LoopBlendPositionY: 0",
        "    m_LoopBlendPositionXZ: 0",
        "    m_KeepOriginalOrientation: 0",
        "    m_KeepOriginalPositionY: 1",
        "    m_KeepOriginalPositionXZ: 0",
        "    m_HeightFromFeet: 0",
        "    m_Mirror: 0",
        "  m_EditorCurves: []",
        "  m_EulerEditorCurves: []",
        "  m_HasGenericRootTransform: 0",
        "  m_HasMotionFloatCurves: 0",
        "  m_Events: []",
    ]) + "\n"


def native_meta(asset_guid: str, main_id: int) -> str:
    return "\n".join([
        "fileFormatVersion: 2",
        f"guid: {asset_guid}",
        "NativeFormatImporter:",
        "  externalObjects: {}",
        f"  mainObjectFileID: {main_id}",
        "  userData: ",
        "  assetBundleName: ",
        "  assetBundleVariant: ",
    ]) + "\n"


def controller(states) -> str:
    machine = local_id("machine")
    out = ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:"]
    transitions = []
    for state_name, clip_guid, facing, moving in states:
        sid = local_id("state:" + state_name)
        tid = local_id("transition:" + state_name)
        transitions.append(tid)
        out += [
            f"--- !u!1101 &{tid}",
            "AnimatorStateTransition:",
            "  m_ObjectHideFlags: 1",
            "  m_CorrespondingSourceObject: {fileID: 0}",
            "  m_PrefabInstance: {fileID: 0}",
            "  m_PrefabAsset: {fileID: 0}",
            "  m_Name: ",
            "  m_Conditions:",
            "  - m_ConditionMode: 6",
            "    m_ConditionEvent: Facing",
            f"    m_EventTreshold: {facing}",
            f"  - m_ConditionMode: {1 if moving else 2}",
            "    m_ConditionEvent: Moving",
            "    m_EventTreshold: 0",
            "  m_DstStateMachine: {fileID: 0}",
            f"  m_DstState: {{fileID: {sid}}}",
            "  m_Solo: 0",
            "  m_Mute: 0",
            "  m_IsExit: 0",
            "  serializedVersion: 3",
            "  m_TransitionDuration: 0",
            "  m_TransitionOffset: 0",
            "  m_ExitTime: 0",
            "  m_HasExitTime: 0",
            "  m_HasFixedDuration: 1",
            "  m_InterruptionSource: 0",
            "  m_OrderedInterruption: 1",
            "  m_CanTransitionToSelf: 0",
            f"--- !u!1102 &{sid}",
            "AnimatorState:",
            "  serializedVersion: 6",
            "  m_ObjectHideFlags: 1",
            "  m_CorrespondingSourceObject: {fileID: 0}",
            "  m_PrefabInstance: {fileID: 0}",
            "  m_PrefabAsset: {fileID: 0}",
            f"  m_Name: {state_name}",
            "  m_Speed: 1",
            "  m_CycleOffset: 0",
            "  m_Transitions: []",
            "  m_StateMachineBehaviours: []",
            "  m_Position: {x: 50, y: 50, z: 0}",
            "  m_IKOnFeet: 0",
            "  m_WriteDefaultValues: 1",
            "  m_Mirror: 0",
            "  m_SpeedParameterActive: 0",
            "  m_MirrorParameterActive: 0",
            "  m_CycleOffsetParameterActive: 0",
            "  m_TimeParameterActive: 0",
            f"  m_Motion: {{fileID: 7400000, guid: {clip_guid}, type: 2}}",
            "  m_Tag: ",
            "  m_SpeedParameter: ",
            "  m_MirrorParameter: ",
            "  m_CycleOffsetParameter: ",
            "  m_TimeParameter: ",
        ]
    default_state = local_id("state:hero_side_idle")
    out += [
        f"--- !u!1107 &{machine}",
        "AnimatorStateMachine:",
        "  serializedVersion: 7",
        "  m_ObjectHideFlags: 1",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  m_Name: Base Layer",
        "  m_ChildStates:",
    ]
    for i, (state_name, _, _, _) in enumerate(states):
        out += ["  - serializedVersion: 1",
                f"    m_State: {{fileID: {local_id('state:' + state_name)}}}",
                f"    m_Position: {{x: {250 + 35 * i}, y: {65 * i}, z: 0}}"]
    out += ["  m_ChildStateMachines: []", "  m_AnyStateTransitions:"]
    out += [f"  - {{fileID: {tid}}}" for tid in transitions]
    out += [
        "  m_EntryTransitions: []",
        "  m_StateMachineTransitions: {}",
        "  m_StateMachineBehaviours: []",
        "  m_AnyStatePosition: {x: 50, y: 20, z: 0}",
        "  m_EntryPosition: {x: 50, y: 120, z: 0}",
        "  m_ExitPosition: {x: 800, y: 120, z: 0}",
        "  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}",
        f"  m_DefaultState: {{fileID: {default_state}}}",
        "--- !u!91 &9100000",
        "AnimatorController:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  m_Name: hero_walk_animator",
        "  serializedVersion: 6",
        "  m_AnimatorParameters:",
        "  - m_Name: Facing",
        "    m_Type: 3",
        "    m_DefaultFloat: 0",
        "    m_DefaultInt: 2",
        "    m_DefaultBool: 0",
        "    m_Controller: {fileID: 9100000}",
        "  - m_Name: Moving",
        "    m_Type: 4",
        "    m_DefaultFloat: 0",
        "    m_DefaultInt: 0",
        "    m_DefaultBool: 0",
        "    m_Controller: {fileID: 9100000}",
        "  m_AnimatorLayers:",
        "  - serializedVersion: 5",
        "    m_Name: Base Layer",
        f"    m_StateMachine: {{fileID: {machine}}}",
        "    m_Mask: {fileID: 0}",
        "    m_Motions: []",
        "    m_Behaviours: []",
        "    m_BlendingMode: 0",
        "    m_SyncedLayerIndex: -1",
        "    m_DefaultWeight: 0",
        "    m_IKPass: 0",
        "    m_SyncedLayerAffectsTiming: 0",
        "    m_Controller: {fileID: 9100000}",
        "  m_EvaluateTransitionsOnStart: 1",
    ]
    return "\n".join(out) + "\n"


def folder_meta(asset_guid: str) -> str:
    return "\n".join(["fileFormatVersion: 2", f"guid: {asset_guid}", "folderAsset: yes",
                      "DefaultImporter:", "  externalObjects: {}", "  userData: ",
                      "  assetBundleName: ", "  assetBundleVariant: "]) + "\n"


def main() -> None:
    sheet = sheet_guid()
    data = json.loads((OUT / "hero_walk_atlas.json").read_text())
    names = {s["name"] for s in data["sprites"]}
    CLIPS.mkdir(exist_ok=True)
    (OUT / "HeroClips.meta").write_text(folder_meta(guid("folder:HeroClips")))
    states = []
    for direction, facing in DIRECTIONS:
        for moving in (False, True):
            name = f"hero_{direction}_{'walk' if moving else 'idle'}"
            frames = [f"{name}_{i}" for i in range(1, 5)] if moving else [name]
            missing = [f for f in frames if f not in names]
            if missing:
                raise SystemExit(f"hero_walk_atlas.json lacks {missing}")
            clip_guid = guid("clip:" + name)
            (CLIPS / f"{name}.anim").write_text(clip(name, frames, sheet))
            (CLIPS / f"{name}.anim.meta").write_text(native_meta(clip_guid, 7400000))
            states.append((name, clip_guid, facing, moving))
    (OUT / "hero_walk_animator.controller").write_text(controller(states))
    (OUT / "hero_walk_animator.controller.meta").write_text(native_meta(guid("controller"), 9100000))


if __name__ == "__main__":
    main()
