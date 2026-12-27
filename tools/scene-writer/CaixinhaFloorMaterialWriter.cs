using helengine.editor;

namespace Caixinha.SceneWriter {
    /// <summary>
    /// Writes the floor's standard material. The imported paper is pure white, so a white floor makes the flat mold disappear
    /// into it; a warm grey floor lit by the scene lands close to the three.js page background while the paper stays brighter.
    /// </summary>
    public sealed class CaixinhaFloorMaterialWriter {
        /// <summary>Assets-relative path of the floor material.</summary>
        public const string MaterialPath = "materials/floor" + EditorFileTemplateRegistry.MaterialExtension;
        /// <summary>Stable authoring identity of the floor material.</summary>
        const string AuthoringAssetId = "ca000000000000000000000000000002";
        /// <summary>Floor albedo in the material settings colour format.</summary>
        const string BaseColor = "#C9C2B6FF";
        /// <summary>Platform that receives the material settings.</summary>
        const string PlatformId = "webgpu";

        /// <summary>
        /// Writes the material settings document with its stable identity.
        /// </summary>
        /// <param name="projectRoot">Absolute Caixinha project root.</param>
        public void Write(string projectRoot) {
            if (string.IsNullOrWhiteSpace(projectRoot)) {
                throw new ArgumentException("Project root must be provided.", nameof(projectRoot));
            }

            MaterialAssetImportSettings settings = new MaterialAssetImportSettings();
            settings.Importer.ImporterId = "helengine.material";
            settings.Importer.SourceChecksum = string.Empty;
            settings.Importer.ProcessedAssetId = MaterialPath;
            MaterialAssetProcessorSettings platform = new MaterialAssetProcessorSettings { SchemaId = "standard-shader" };
            platform.FieldValues["use-custom-shader"] = "false";
            platform.FieldValues["texture-id"] = string.Empty;
            platform.FieldValues["emissive-texture-id"] = string.Empty;
            platform.FieldValues["casts-shadow"] = "false";
            platform.FieldValues["receives-shadow"] = "true";
            platform.FieldValues["base-color"] = BaseColor;
            settings.Processor.Platforms[PlatformId] = platform;
            string fullPath = Path.Combine(projectRoot, "assets", MaterialPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            new MaterialAssetSettingsService(projectRoot).Save(fullPath, settings, AuthoringAssetId, Array.Empty<string>());
        }
    }
}
