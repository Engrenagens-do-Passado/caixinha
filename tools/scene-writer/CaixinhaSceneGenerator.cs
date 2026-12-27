using System.Security.Cryptography;
using System.Text.Json;
using helengine;
using helengine.editor;
using helengine.files;
using helengine.projectfile;

namespace Caixinha.SceneWriter {
    /// <summary>Authors the Caixinha scene through the engine scene, component and project serializers.</summary>
    public sealed class CaixinhaSceneGenerator {
        /// <summary>Canonical project-relative scene path.</summary>
        public const string ScenePath = "scenes/Caixinha.helen";
        /// <summary>Stable authoring identity of the scene.</summary>
        public const string SceneAssetId = "ca000000000000000000000000000001";
        /// <summary>Platform that receives the scene selection and boot routing.</summary>
        public const string PlatformId = "webgpu";
        /// <summary>Serializer for the engine reflected component payloads.</summary>
        readonly AutomaticScriptComponentPersistenceDescriptor Descriptor = new(new ScriptComponentReflectionSchemaBuilder());
        /// <summary>Public engine authoring service for mesh payloads.</summary>
        readonly GeneratedSceneComponentAuthoringService Authoring = new();

        /// <summary>Distance between neighbouring boxes on X, as on the three.js comparison page.</summary>
        const float BoxSpacing = 13f;
        /// <summary>Overview camera position, the HOME pose of the three.js comparison page.</summary>
        static readonly float3 CameraPosition = new float3(0f, 34f, 60f);
        /// <summary>Point the overview camera looks at.</summary>
        static readonly float3 CameraTarget = new float3(0f, 0.5f, 0f);
        /// <summary>Position of the three.js sun; the light shines from it towards the origin.</summary>
        static readonly float3 SunPosition = new float3(-18f, 16f, 12f);
        /// <summary>Shadow range from the camera; the default 50 stops short of the boxes seen from the 68-unit overview.</summary>
        const float ShadowDistance = 140f;
        /// <summary>Background colour of the three.js comparison page (#e9e4da).</summary>
        static readonly float4 BackgroundColor = new float4(0.914f, 0.894f, 0.855f, 1f);

        /// <summary>Builds the scene: camera, shadowed sun, floor plane, the four blueprint instances and the controller.</summary>
        /// <param name="projectRoot">Project root whose generated blueprints the instances reference.</param>
        /// <returns>Scene ready for the engine asset serializer.</returns>
        public SceneAsset CreateScene(string projectRoot) {
            SceneAssetReference plane = EngineSceneAssetReferenceFactory.CreatePlaneModel();

            SceneEntityAsset camera = CreateEntity(1, "Camera", CameraPosition);
            camera.LocalOrientation = LookAt(CameraPosition, CameraTarget);
            camera.Components = [Record(new CameraComponent {
                FieldOfView = (float)(32d * Math.PI / 180d),
                LayerMask = 1,
                Viewport = new float4(0f, 0f, 1f, 1f),
                NearPlaneDistance = 0.1f,
                FarPlaneDistance = 600f,
                ClearSettings = new CameraClearSettings(true, BackgroundColor, true, 1f, false, 0)
            }, 0)];

            SceneEntityAsset sun = CreateEntity(2, "Sun", SunPosition);
            sun.LocalOrientation = LookAt(SunPosition, float3.Zero);
            sun.Components = [
                Record(new DirectionalLightComponent { Color = new float4(1f, 0.96f, 0.90f, 1f), Intensity = 1.9f, ShadowsEnabled = true, ShadowDistance = ShadowDistance }, 0),
                Record(new AmbientLightComponent { Color = new float4(0.96f, 0.95f, 0.93f, 1f), Intensity = 0.9f }, 1)
            ];

            List<SceneEntityAsset> roots = [camera, sun];
            List<SceneAssetReference> references = [plane];
            SceneEntityReference[] boxes = new SceneEntityReference[CaixinhaModelImporter.VersionCount];
            using (EditorAssetReferenceResolver resolver = new EditorAssetReferenceResolver(projectRoot)) {
                string floorMaterialPath = Path.Combine(projectRoot, "assets", CaixinhaFloorMaterialWriter.MaterialPath.Replace('/', Path.DirectorySeparatorChar));
                SceneAssetReference floorMaterial = resolver.CreateFileReference(floorMaterialPath, AssetEntryKind.Material);
                SceneEntityAsset floor = CreateEntity(3, "Floor", new float3(0f, -0.002f, 0f));
                floor.LocalScale = new float3(100f, 1f, 100f);
                floor.Components = [Mesh(plane, floorMaterial)];
                roots.Add(floor);
                references.Add(floorMaterial);
                for (int index = 0; index < CaixinhaModelImporter.VersionCount; index++) {
                    int version = index + 1;
                    string blueprintPath = Path.Combine(projectRoot, "assets", CaixinhaModelImporter.GetBlueprintPath(version).Replace('/', Path.DirectorySeparatorChar));
                    SceneAssetReference blueprint = resolver.CreateFileReference(blueprintPath, AssetEntryKind.Blueprint);
                    uint id = (uint)(10 + index);
                    float x = (index - (CaixinhaModelImporter.VersionCount - 1) / 2f) * BoxSpacing;
                    SceneEntityAsset box = CreateEntity(id, "Versao " + version, new float3(x, 0f, 0f));
                    box.Components = [Instance(blueprint)];
                    roots.Add(box);
                    references.Add(blueprint);
                    boxes[index] = new SceneEntityReference { EntityId = id };
                }
            }

            SceneEntityAsset controller = CreateEntity(20, "ComparisonController", float3.Zero);
            controller.Components = [Record(new ComparisonController { Boxes = boxes, CameraEntity = new SceneEntityReference { EntityId = camera.Id } }, 0)];
            roots.Add(controller);

            return new SceneAsset {
                Id = ScenePath,
                AuthoringAssetId = SceneAssetId,
                RootEntities = roots.ToArray(),
                AssetReferences = references.ToArray()
            };
        }

        /// <summary>Orientation of an entity at <paramref name="from"/> whose local -Z (the camera and light forward) points at <paramref name="to"/>.</summary>
        /// <param name="from">Entity position.</param>
        /// <param name="to">Point to face.</param>
        /// <returns>Yaw-then-pitch orientation with no roll.</returns>
        static float4 LookAt(float3 from, float3 to) {
            double dx = (double)(to.X - from.X);
            double dy = (double)(to.Y - from.Y);
            double dz = (double)(to.Z - from.Z);
            double yaw = Math.Atan2(-dx, -dz);
            double pitch = Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz));
            float4.CreateFromYawPitchRoll(yaw, pitch, 0d, out float4 orientation);
            return orientation;
        }

        /// <summary>Writes the binary scene, selects it for the platform and routes it as the boot scene.</summary>
        /// <param name="projectRoot">Existing Caixinha project root.</param>
        public async Task GenerateAsync(string projectRoot) {
            string projectFile = Path.Combine(projectRoot, "project.heproj");
            ProjectFileReadResult result = await new ProjectFileReader().ReadAsync(projectFile);
            if (!result.Succeeded) {
                throw new InvalidOperationException("Helengine rejected project.heproj: " + string.Join("; ", result.Errors.Select(error => error.Message)));
            }
            string sceneFile = Path.Combine(projectRoot, "assets", ScenePath);
            Directory.CreateDirectory(Path.GetDirectoryName(sceneFile));
            // The scene is built first: resolving the blueprint references scans the assets folder, which must not see a truncated scene.
            SceneAsset scene = CreateScene(projectRoot);
            using (FileStream stream = File.Create(sceneFile)) {
                helengine.files.AssetSerializer.Serialize(stream, scene);
            }
            string hash = "sha256:" + Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(sceneFile))).ToLowerInvariant();
            SceneAssetReference sceneReference = helengine.SceneAssetReferenceFactory.CreateFileSystemReference(SceneAssetId, ScenePath, hash);
            EditorProjectBuildConfigDocument buildConfig = new() {
                Platforms = [new EditorProjectPlatformBuildConfigDocument {
                    PlatformId = PlatformId,
                    SelectedSceneReferences = [sceneReference],
                    SceneOrders = [new EditorBuildSceneOrderDocument { SceneReference = sceneReference, OrderNumber = 1 }]
                }]
            };
            Directory.CreateDirectory(Path.Combine(projectRoot, "settings"));
            await File.WriteAllTextAsync(Path.Combine(projectRoot, "settings", "build_config.json"),
                JsonSerializer.Serialize(buildConfig, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true }));
            ProjectFileDocument project = result.Document;
            project.SceneRouting = new ProjectSceneRoutingDocument {
                Platforms = new Dictionary<string, ProjectPlatformSceneRoutingDocument> {
                    [PlatformId] = new() { BootSceneId = SceneIdUtility.FromPath(ScenePath) }
                }
            };
            await new ProjectFileWriter().WriteAsync(projectFile, project);
            Console.WriteLine("Generated " + ScenePath + " and routed it as the " + PlatformId + " boot scene.");
        }

        /// <summary>Creates one gameplay-layer entity.</summary>
        /// <param name="id">Stable entity identity within the scene.</param>
        /// <param name="name">Editor display name.</param>
        /// <param name="position">Authored position.</param>
        /// <returns>Entity ready to receive component records.</returns>
        static SceneEntityAsset CreateEntity(uint id, string name, float3 position) {
            return new SceneEntityAsset { Id = id, Name = name, LayerMask = 1, LocalPosition = position, LocalScale = float3.One, LocalOrientation = float4.Identity };
        }

        /// <summary>Serializes an automatic component with the reflection schema used by editor-authored scenes.</summary>
        /// <param name="component">Component and authored properties to persist.</param>
        /// <param name="index">Component order within the entity.</param>
        /// <returns>Current engine component record.</returns>
        SceneComponentAssetRecord Record(Component component, int index) => Descriptor.SerializeComponent(component, index, null);

        /// <summary>Serializes a blueprint instance through the engine's registered blueprint-instance descriptor.</summary>
        /// <param name="blueprint">Canonical reference of the generated blueprint.</param>
        /// <returns>Blueprint instance record, the only component of its entity.</returns>
        static SceneComponentAssetRecord Instance(SceneAssetReference blueprint) {
            BlueprintInstanceComponent instance = new BlueprintInstanceComponent { BlueprintAssetReference = blueprint };
            return new ComponentPersistenceRegistry().GetDescriptor(instance).SerializeComponent(instance, 0, new EntityComponentSaveState());
        }

        /// <summary>Creates a mesh record through the public engine authoring API.</summary>
        /// <param name="model">Generated primitive model.</param>
        /// <param name="material">Generated engine material.</param>
        /// <returns>Mesh record with the engine tagged payload.</returns>
        SceneComponentAssetRecord Mesh(SceneAssetReference model, SceneAssetReference material) {
            return new SceneComponentAssetRecord { ComponentTypeId = "helengine.MeshComponent", ComponentIndex = 0, Payload = Authoring.CreateMeshPayload(model, material) };
        }
    }
}
