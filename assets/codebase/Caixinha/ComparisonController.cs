using System.Globalization;
using helengine;
using helengine.animation.runtime;

namespace Caixinha {
    /// <summary>
    /// Drives the four caixinha versions from the host page. Messages only record the requested state; the next frame
    /// applies it to every box (animation time, flip) and to the camera (focus), then reports the time back on "estado".
    /// The engine never advances the clips itself: the page owns playback and scrubs with "tempo".
    /// </summary>
    public sealed class ComparisonController : UpdateComponent {
        /// <summary>Channel carrying the animation time in invariant-culture seconds.</summary>
        const string TempoChannel = "tempo";
        /// <summary>Channel carrying "1" to show the bottom of every box and "0" to show the lid again.</summary>
        const string VirarChannel = "virar";
        /// <summary>Channel carrying the index of the box to frame, or "-1" for the overview.</summary>
        const string FocarChannel = "focar";
        /// <summary>Channel on which the controller reports the applied time in whole milliseconds.</summary>
        const string EstadoChannel = "estado";
        /// <summary>Height of the box centre above the animated "Caixinha" node, the pivot of the flip (from the three.js page).</summary>
        const double FlipCentreOffset = 0.3d;
        /// <summary>Camera offset from the focused box along X, as on the three.js page.</summary>
        const double FocusOffsetX = 13d;
        /// <summary>Camera height when a box is focused.</summary>
        const double FocusHeight = 13d;
        /// <summary>Camera distance along Z when a box is focused.</summary>
        const double FocusOffsetZ = 21d;
        /// <summary>Height of the point the focused camera looks at.</summary>
        const double FocusTargetHeight = 0.6d;

        /// <summary>Backing field of <see cref="Boxes"/>.</summary>
        SceneEntityReference[] BoxesValue = Array.Empty<SceneEntityReference>();
        /// <summary>Backing field of <see cref="CameraEntity"/>.</summary>
        SceneEntityReference CameraEntityValue = new SceneEntityReference();
        /// <summary>Instance root of each box, resolved on the first frame.</summary>
        Entity[] Roots;
        /// <summary>Animated "Caixinha" node of each box (the expanded blueprint root), whose height sets the flip pivot.</summary>
        Entity[] BoxNodes;
        /// <summary>Animation player of each box, found on the expanded blueprint root.</summary>
        HierarchyAnimationPlayerComponent[] Players;
        /// <summary>Authored position of each instance root, restored when the boxes are not flipped.</summary>
        float3[] RootPositions;
        /// <summary>Camera entity, resolved on the first frame.</summary>
        Entity Camera;
        /// <summary>Authored camera position used by the overview.</summary>
        float3 HomePosition;
        /// <summary>Authored camera orientation used by the overview.</summary>
        float4 HomeOrientation;
        /// <summary>Animation time requested by the page, in seconds.</summary>
        double RequestedTime;
        /// <summary>Whether the page asked to show the bottom of the boxes.</summary>
        bool RequestedFlip;
        /// <summary>Box index the page asked to frame, or -1 for the overview.</summary>
        int RequestedFocus = -1;
        /// <summary>Whether a message arrived since the last applied frame.</summary>
        bool Changed;

        /// <summary>
        /// Gets or sets the instance root of each box, in version order. Each root's expanded blueprint carries one
        /// <see cref="HierarchyAnimationPlayerComponent"/>.
        /// </summary>
        public SceneEntityReference[] Boxes {
            get { return BoxesValue; }
            set {
                if (value == null) {
                    throw new ArgumentNullException(nameof(value));
                }

                BoxesValue = value;
            }
        }

        /// <summary>
        /// Gets or sets the camera that "focar" moves.
        /// </summary>
        public SceneEntityReference CameraEntity {
            get { return CameraEntityValue; }
            set {
                if (value == null) {
                    throw new ArgumentNullException(nameof(value));
                }

                CameraEntityValue = value;
            }
        }

        /// <summary>
        /// Subscribes to host messages; fails when the platform provides no host message backend.
        /// </summary>
        /// <param name="entity">Entity that owns the controller.</param>
        public override void ComponentInitialized(Entity entity) {
            base.ComponentInitialized(entity);
            if (Core.Instance.HostMessages == null) {
                throw new InvalidOperationException("ComparisonController requires a platform host message backend.");
            }

            Core.Instance.HostMessages.MessageReceived += OnHostMessage;
        }

        /// <summary>
        /// Stops listening for host messages once the controller leaves its entity.
        /// </summary>
        /// <param name="entity">Entity that owned the controller.</param>
        public override void ComponentRemoved(Entity entity) {
            Core.Instance.HostMessages.MessageReceived -= OnHostMessage;
            base.ComponentRemoved(entity);
        }

        /// <summary>
        /// Resolves the boxes on the first frame, then applies the requested state and reports it when a message changed it.
        /// </summary>
        public override void Update() {
            base.Update();
            if (Players == null) {
                Resolve();
            }

            if (!Changed) {
                return;
            }

            Changed = false;
            for (int index = 0; index < Players.Length; index++) {
                Players[index].Seek(RequestedTime);
                ApplyFlip(index);
            }

            ApplyFocus();
            int milliseconds = (int)Math.Round(Players[0].Time * 1000d);
            Core.Instance.HostMessages.Send(EstadoChannel, milliseconds.ToString());
        }

        /// <summary>
        /// Records one host message for the next frame.
        /// </summary>
        /// <param name="channel">Channel the host posted on.</param>
        /// <param name="payload">Message body.</param>
        void OnHostMessage(string channel, string payload) {
            if (channel == TempoChannel) {
                RequestedTime = double.Parse(payload, CultureInfo.InvariantCulture);
            } else if (channel == VirarChannel) {
                if (payload == "1") {
                    RequestedFlip = true;
                } else if (payload == "0") {
                    RequestedFlip = false;
                } else {
                    throw new InvalidOperationException("The \"virar\" payload must be \"0\" or \"1\", not \"" + payload + "\".");
                }
            } else if (channel == FocarChannel) {
                int focus = int.Parse(payload, CultureInfo.InvariantCulture);
                if (focus < -1 || focus >= BoxesValue.Length) {
                    throw new InvalidOperationException("The \"focar\" payload must be -1 or a box index, not \"" + payload + "\".");
                }

                RequestedFocus = focus;
            } else {
                return;
            }

            Changed = true;
        }

        /// <summary>
        /// Finds the instance roots, their animated nodes and their players, and remembers the authored camera pose.
        /// </summary>
        void Resolve() {
            if (BoxesValue.Length == 0) {
                throw new InvalidOperationException("ComparisonController needs at least one box.");
            }

            Camera = RequireEntity(CameraEntityValue, "camera");
            HomePosition = Camera.LocalPosition;
            HomeOrientation = Camera.LocalOrientation;
            Roots = new Entity[BoxesValue.Length];
            BoxNodes = new Entity[BoxesValue.Length];
            RootPositions = new float3[BoxesValue.Length];
            Players = new HierarchyAnimationPlayerComponent[BoxesValue.Length];
            for (int index = 0; index < BoxesValue.Length; index++) {
                Entity root = RequireEntity(BoxesValue[index], "box " + index);
                if (root.Children.Count != 1) {
                    throw new InvalidOperationException("Box " + index + " must hold exactly one expanded blueprint root, but has " + root.Children.Count + " children.");
                }

                Entity blueprintRoot = root.Children[0];
                Players[index] = FindPlayer(blueprintRoot, index);
                Roots[index] = root;
                // The glTF scene has one top node, "Caixinha", so the importer makes it the blueprint root.
                BoxNodes[index] = blueprintRoot;
                RootPositions[index] = root.LocalPosition;
            }
        }

        /// <summary>
        /// Returns the entity a reference resolved to, failing when scene loading left it unresolved.
        /// </summary>
        /// <param name="reference">Authored entity reference.</param>
        /// <param name="label">Name used in the failure message.</param>
        /// <returns>Resolved entity.</returns>
        static Entity RequireEntity(SceneEntityReference reference, string label) {
            if (reference == null || reference.ResolvedEntity == null) {
                throw new InvalidOperationException("ComparisonController " + label + " reference is not resolved.");
            }

            return reference.ResolvedEntity;
        }

        /// <summary>
        /// Returns the animation player on an expanded blueprint root.
        /// </summary>
        /// <param name="blueprintRoot">Root entity of the expanded blueprint.</param>
        /// <param name="index">Box index used in the failure message.</param>
        /// <returns>The blueprint root's player.</returns>
        static HierarchyAnimationPlayerComponent FindPlayer(Entity blueprintRoot, int index) {
            List<Component> components = blueprintRoot.Components;
            for (int componentIndex = 0; componentIndex < components.Count; componentIndex++) {
                HierarchyAnimationPlayerComponent player = components[componentIndex] as HierarchyAnimationPlayerComponent;
                if (player != null) {
                    return player;
                }
            }

            throw new InvalidOperationException("Box " + index + " has no HierarchyAnimationPlayerComponent on its blueprint root.");
        }

        /// <summary>
        /// Turns one box 180 degrees about Z around its centre so the bottom faces up, or restores it. The centre follows the
        /// animated "Caixinha" node, so the flipped box keeps resting on the floor while the time changes.
        /// </summary>
        /// <param name="index">Box index.</param>
        void ApplyFlip(int index) {
            Entity root = Roots[index];
            float3 authored = RootPositions[index];
            if (!RequestedFlip) {
                root.LocalOrientation = float4.Identity;
                root.LocalPosition = authored;
                return;
            }

            double centre = (double)BoxNodes[index].LocalPosition.Y + FlipCentreOffset;
            float4.CreateFromAxisAngle(float3.UnitZ, Math.PI, out float4 flipped);
            root.LocalOrientation = flipped;
            root.LocalPosition = new float3(authored.X, authored.Y + 2d * centre, authored.Z);
        }

        /// <summary>
        /// Places the camera in front of the focused box looking at it, or back on the authored overview.
        /// </summary>
        void ApplyFocus() {
            if (RequestedFocus < 0) {
                Camera.LocalPosition = HomePosition;
                Camera.LocalOrientation = HomeOrientation;
                return;
            }

            double boxX = (double)RootPositions[RequestedFocus].X;
            double eyeX = boxX + FocusOffsetX;
            double toTargetX = boxX - eyeX;
            double toTargetY = FocusTargetHeight - FocusHeight;
            double toTargetZ = -FocusOffsetZ;
            double horizontal = Math.Sqrt(toTargetX * toTargetX + toTargetZ * toTargetZ);
            // The camera looks down local -Z: yaw turns -Z towards the target, pitch tilts it down.
            double yaw = Math.Atan2(-toTargetX, -toTargetZ);
            double pitch = Math.Atan2(toTargetY, horizontal);
            float4.CreateFromYawPitchRoll(yaw, pitch, 0d, out float4 orientation);
            Camera.LocalPosition = new float3(eyeX, FocusHeight, FocusOffsetZ);
            Camera.LocalOrientation = orientation;
        }
    }
}
