using helengine;
using helengine.editor;

namespace Caixinha.SceneWriter {
    /// <summary>
    /// Imports the four exported caixinha glb files in scene mode through the engine import pipeline, so each one gets a
    /// <c>.generated</c> folder with a blueprint, meshes, materials and the animation clip with its paused player.
    /// </summary>
    public sealed class CaixinhaModelImporter {
        /// <summary>Number of printed versions, one glb per version.</summary>
        public const int VersionCount = 4;

        /// <summary>Platform whose processor settings the import applies to generated models.</summary>
        const string ImportPlatformId = "webgpu";

        /// <summary>Project root that owns the assets folder.</summary>
        readonly string ProjectRootPath;

        /// <summary>
        /// Creates an importer for one project.
        /// </summary>
        /// <param name="projectRootPath">Absolute Caixinha project root.</param>
        public CaixinhaModelImporter(string projectRootPath) {
            if (string.IsNullOrWhiteSpace(projectRootPath)) {
                throw new ArgumentException("Project root must be provided.", nameof(projectRootPath));
            }

            ProjectRootPath = projectRootPath;
        }

        /// <summary>
        /// Gets the assets-relative path of one version's glb.
        /// </summary>
        /// <param name="version">Version number, 1 to <see cref="VersionCount"/>.</param>
        /// <returns>Assets-relative glb path with forward slashes.</returns>
        public static string GetModelPath(int version) {
            if (version < 1 || version > VersionCount) {
                throw new ArgumentOutOfRangeException(nameof(version), "Caixinha versions are numbered 1 to " + VersionCount + ".");
            }

            return "models/caixinha_v" + version + ".glb";
        }

        /// <summary>
        /// Gets the assets-relative path of the blueprint that the scene import writes for one version.
        /// </summary>
        /// <param name="version">Version number, 1 to <see cref="VersionCount"/>.</param>
        /// <returns>Assets-relative blueprint path with forward slashes.</returns>
        public static string GetBlueprintPath(int version) {
            return GetModelPath(version) + ".generated/caixinha_v" + version + BlueprintAsset.FileExtension;
        }

        /// <summary>
        /// Switches every version's import settings to scene mode and imports it, failing when a glb or its blueprint is missing.
        /// </summary>
        public void ImportAll() {
            string assetsRootPath = Path.Combine(ProjectRootPath, "assets");
            ContentManager contentManager = new ContentManager(new HostFileSystemContentStreamSource(assetsRootPath));
            AssetImportManager manager = new AssetImportManager(ProjectRootPath, contentManager);
            manager.CurrentPlatformId = ImportPlatformId;
            IReadOnlyList<IAssetImporterRegistration> registrations = PortableImporterFactory.CreateDefault();
            for (int index = 0; index < registrations.Count; index++) {
                registrations[index].Register(manager.ImporterRegistry);
            }

            for (int version = 1; version <= VersionCount; version++) {
                string sourcePath = Path.Combine(assetsRootPath, GetModelPath(version).Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath)) {
                    throw new FileNotFoundException("Run tools/blender/export_versions.py first; missing exported version.", sourcePath);
                }

                ModelAssetImportSettings settings = manager.LoadOrCreateModelImportSettings(sourcePath);
                settings.Mode = ModelImportMode.Scene;
                manager.SaveModelImportSettings(sourcePath, settings);
                manager.ImportModel(sourcePath);
                string blueprintPath = Path.Combine(assetsRootPath, GetBlueprintPath(version).Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(blueprintPath)) {
                    throw new InvalidOperationException("The scene import of " + GetModelPath(version) + " did not write " + GetBlueprintPath(version) + ".");
                }

                Console.WriteLine("Imported " + GetModelPath(version) + " in scene mode.");
            }
        }
    }
}
