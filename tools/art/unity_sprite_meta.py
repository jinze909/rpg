"""Write a Unity Multiple-sprite TextureImporter .meta for a generated sheet.

M7 (Sprite Atlas V2) wants game sprites to be imported assets, not
runtime Sprite.Create cuts. This turns a generated PNG + its atlas JSON
(tools/art/pixelkit.Sheet format: rects bottom-up, normalized pivots,
pixelsPerUnit) into a Unity 6 TextureImporter meta with one sprite per
JSON entry, keeping the PNG's existing GUID and readability.

The internal IDs and sprite IDs are derived from the sprite name, so
regenerating a sheet keeps every reference (atlases, clips) stable.

usage: python3 tools/art/unity_sprite_meta.py PNG ATLAS_JSON
"""
import hashlib
import json
import re
import sys
from pathlib import Path


def internal_id(name: str) -> int:
    value = int.from_bytes(hashlib.sha1(("rpg-sprite:" + name).encode()).digest()[:8], "little", signed=True)
    return value if value not in (0, 21300000) else 1


def sprite_id(name: str) -> str:
    return hashlib.md5(("rpg-sprite-id:" + name).encode()).hexdigest()


def fmt(v: float) -> str:
    return ("%.6f" % v).rstrip("0").rstrip(".") or "0"


def build(png: Path, data: dict, guid: str, readable: int) -> str:
    sprites = [s for s in data["sprites"] if s.get("name") and s.get("w", 0) > 0 and s.get("h", 0) > 0]
    names = [s["name"] for s in sprites]
    if len(names) != len(set(names)):
        raise SystemExit(f"{png}: duplicate sprite names")
    ppu = int(data["pixelsPerUnit"])
    out = ["fileFormatVersion: 2", f"guid: {guid}", "TextureImporter:", "  internalIDToNameTable:"]
    for name in names:
        out += ["  - first:", f"      213: {internal_id(name)}", f"    second: {name}"]
    out += TEMPLATE_HEAD.format(readable=readable, ppu=ppu).splitlines()
    out += ["  spriteSheet:", "    serializedVersion: 2", "    sprites:"]
    for s in sprites:
        out += [
            "    - serializedVersion: 2",
            f"      name: {s['name']}",
            "      rect:",
            "        serializedVersion: 2",
            f"        x: {s['x']}",
            f"        y: {s['y']}",
            f"        width: {s['w']}",
            f"        height: {s['h']}",
            "      alignment: 9",
            f"      pivot: {{x: {fmt(s.get('pivotX', 0.5))}, y: {fmt(s.get('pivotY', 0.5))}}}",
            "      border: {x: 0, y: 0, z: 0, w: 0}",
            "      customData: ",
            "      outline: []",
            "      physicsShape: []",
            "      tessellationDetail: -1",
            "      bones: []",
            f"      spriteID: {sprite_id(s['name'])}",
            f"      internalID: {internal_id(s['name'])}",
            "      vertices: []",
            "      indices: ",
            "      edges: []",
            "      weights: []",
        ]
    out += TEMPLATE_TAIL.splitlines()
    for name in names:
        out.append(f"      {name}: {internal_id(name)}")
    out += [
        "  mipmapLimitGroupName: ",
        "  pSDRemoveMatte: 0",
        "  userData: ",
        "  assetBundleName: ",
        "  assetBundleVariant: ",
    ]
    return "\n".join(out) + "\n"


TEMPLATE_HEAD = """  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: {readable}
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 2
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0"""

TEMPLATE_TAIL = """    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable:"""


def main(png_path: str, json_path: str) -> None:
    png = Path(png_path)
    meta = Path(png_path + ".meta")
    old = meta.read_text()
    guid = re.search(r"^guid: ([0-9a-f]{32})$", old, re.M).group(1)
    readable = int(re.search(r"^  isReadable: (\d)$", old, re.M).group(1))
    data = json.loads(Path(json_path).read_text())
    meta.write_text(build(png, data, guid, readable))


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
