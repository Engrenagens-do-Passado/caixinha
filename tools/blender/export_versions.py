"""Exports the four printed versions of the caixinha as separate glb files.

Run headless:  blender -b --factory-startup -P export_versions.py

Opens caixinha.blend in the configured source folder (never saved back), swaps the image of the
"Arte impressa" material for texturas\\versao_N.jpg and writes assets\\models\\caixinha_vN.glb in this
project. The glTF options are the ones build_caixinha.py `export` uses, so the animation matches the
three.js reference page, except that the scene animation is not split by object.
"""
import os
import sys
from pathlib import Path

import bpy

SOURCE_FILE = Path(__file__).resolve().parents[2] / "private" / "source-directory.txt"
SOURCE_DIR = os.environ.get("CAIXINHA_SOURCE_DIR") or SOURCE_FILE.read_text(encoding="utf-8-sig").strip()
BLEND = os.path.join(SOURCE_DIR, "caixinha.blend")
TEXTURES = os.path.join(SOURCE_DIR, "texturas")
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(PROJECT, "assets", "models")
ART_MATERIAL = "Arte impressa"
VERSIONS = (1, 2, 3, 4)


def art_image_node():
    material = bpy.data.materials.get(ART_MATERIAL)
    if material is None or not material.use_nodes:
        raise RuntimeError("material '%s' with nodes not found in %s" % (ART_MATERIAL, BLEND))
    nodes = [n for n in material.node_tree.nodes if n.type == "TEX_IMAGE"]
    if len(nodes) != 1:
        raise RuntimeError("expected one image node in '%s', found %d" % (ART_MATERIAL, len(nodes)))
    return nodes[0]


def export_version(n):
    bpy.ops.wm.open_mainfile(filepath=BLEND, load_ui=False)
    image_path = os.path.join(TEXTURES, "versao_%d.jpg" % n)
    if not os.path.exists(image_path):
        raise RuntimeError("missing " + image_path)
    image = bpy.data.images.load(image_path, check_existing=False)
    image.name = "versao_%d" % n
    art_image_node().image = image
    glb = os.path.join(OUT_DIR, "caixinha_v%d.glb" % n)
    bpy.ops.export_scene.gltf(
        filepath=glb,
        export_format="GLB",
        export_apply=True,
        export_animations=True,
        export_animation_mode="SCENE",
        export_force_sampling=True,
        # One glTF animation for the whole scene: the engine player drives one clip per blueprint, while the
        # default (split by object) gives 16 clips that three.js plays together.
        export_anim_scene_split_object=False,
        export_frame_range=True,
        export_cameras=False,
        export_lights=False,
        export_image_format="JPEG",
    )
    print("OK", glb)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for n in VERSIONS:
        export_version(n)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:  # headless run: make the failure visible in the exit code
        print("FAILED:", exc)
        sys.exit(1)
