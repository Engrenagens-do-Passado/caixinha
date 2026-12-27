# Caixinha

This Helengine project compares four print variants of a folding box in a WebGPU scene. The controller, scene, floor material and import tools live here. Supply the original model and artwork locally.

1. Set `CAIXINHA_SOURCE_DIR` to the folder containing `caixinha.blend`, `build_caixinha.py` and `texturas/versao_1.jpg` through `texturas/versao_4.jpg`. You can also put the folder path on one line in `private/source-directory.txt`.
2. Run [the Blender export](tools/blender/export_versions.py) to create the four local GLB files in `assets/models`. Import those models in Helengine so the scene can resolve their generated blueprints.
3. Use [the scene writer](tools/scene-writer/Caixinha.SceneWriter.csproj) when the models change. Check the Helengine paths in [the WebGPU build script](tools/build.ps1) before building.

The page generator reads the step labels from the source script without running Blender. Exported models, artwork, caches and local paths stay outside Git.
