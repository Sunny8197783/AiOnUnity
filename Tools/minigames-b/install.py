# Copies the minigames-b renders into Resources/Minigames/B as game textures (python -I install.py <items> <plates> <project>).
# Items go to 128 px a grid cell; every picture gets its transparent pixels filled with the nearest opaque colour (so
# bilinear filtering and mipmaps never pull a dark fringe in from the transparent black) and a .meta that imports it
# as a clamped, non-power-of-two-kept UI texture. A .meta is written only once (its GUID must stay stable).
import os, sys, uuid, glob
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # -I drops the script's folder; cards.py is ours
from cards import uncard

items_dir, plates_dir, project = sys.argv[1], sys.argv[2], sys.argv[3]
dst_root = os.path.join(project, 'Assets', '_AiOn', 'Resources', 'Minigames', 'B')

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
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
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 1
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {maxsize}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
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
    maxTextureSize: {maxsize}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {maxsize}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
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
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def bleed(im):
    """Transparent pixels take the colour of the nearest opaque one (a few dilation passes), alpha kept."""
    a = np.asarray(im, dtype=np.float32)
    rgb, al = a[..., :3].copy(), a[..., 3]
    known = al > 8
    for _ in range(24):
        if known.all():
            break
        acc = np.zeros_like(rgb); cnt = np.zeros(al.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            sh_k = np.roll(np.roll(known, dy, 0), dx, 1)
            sh_c = np.roll(np.roll(rgb, dy, 0), dx, 1)
            acc += sh_c * sh_k[..., None]; cnt += sh_k
        grow = (~known) & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        known = known | grow
    out = np.concatenate([rgb, al[..., None]], -1).clip(0, 255).astype(np.uint8)
    return Image.fromarray(out, 'RGBA')


def mult4(im):
    w, h = im.size
    W, H = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    if (W, H) == (w, h):
        return im
    c = Image.new('RGBA', (W, H), (0, 0, 0, 0)); c.paste(im, ((W - w) // 2, (H - h) // 2)); return c


def write(im, rel, maxsize=2048):
    path = os.path.join(dst_root, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # folder .meta files are left to Unity (another workstream shares Resources/Minigames)
    bleed(mult4(im)).save(path, optimize=True)
    meta = path + '.meta'
    if not os.path.exists(meta):
        open(meta, 'w', newline='\n').write(META.format(guid=uuid.uuid4().hex, maxsize=maxsize))
    return path, os.path.getsize(path)


report = []
for f in sorted(glob.glob(os.path.join(items_dir, '*.png'))):
    im = Image.open(f).convert('RGBA')
    im = im.resize((im.width // 2, im.height // 2), Image.LANCZOS)  # 256 -> 128 px a cell
    im = uncard(im)[0]  # only the contact shadow, not a dark card the size of the cell
    report.append(write(im, os.path.join('Items', os.path.basename(f)), 512))

plates = {
    'bag_interior.png': None, 'bag_lid.png': None, 'zip_teeth.png': None, 'zip_pull.png': 'crop',
    'backpack_0.png': None, 'backpack_1.png': None, 'backpack_2.png': None, 'backpack_3.png': None, 'backpack_4.png': None,
    'phone.png': None, 'radio_body.png': None, 'radio_knob.png': None,
}
for name, how in plates.items():
    im = Image.open(os.path.join(plates_dir, name)).convert('RGBA')
    if how == 'crop':
        bb = im.getchannel('A').point(lambda v: 255 if v > 6 else 0).getbbox()
        if bb:
            im = im.crop((max(0, bb[0] - 2), max(0, bb[1] - 2), min(im.width, bb[2] + 2), min(im.height, bb[3] + 2)))
    report.append(write(im, os.path.join('Plates', name), 4096 if im.width > 2048 or im.height > 2048 else 2048))

total = 0
for p, s in report:
    total += s
    print(os.path.relpath(p, project).replace('\\', '/'), s)
print('TOTAL', len(report), total)
