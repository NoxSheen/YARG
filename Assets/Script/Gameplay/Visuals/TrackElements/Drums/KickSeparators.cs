using System.Collections.Generic;
using UnityEngine;
using YARG.Gameplay.Player;

namespace YARG.Gameplay.Visuals
{
    /// <summary>
    /// Splits the drums kick bar into one segment per pad lane with beveled dark dividers. The kick model
    /// is a single bar, so the dividers are raised wedges, merged into a single mesh, placed over it at
    /// the boundaries between lanes.
    /// </summary>
    public static class KickSeparators
    {
        private const string CONTAINER_NAME = "Kick Separators";
        private const string FADE_EXCLUDE_LAYER = "FadeExclude";

        // All sizes are in track units (the whole track is TrackPlayer.TRACK_WIDTH wide). A divider is
        // a raised wedge with sloped sides and a flat top. Seen from above, it is widest at the far edge
        // of the bar, and tapers to that fraction of the width at its near end.
        private const float DIVIDER_BASE_WIDTH = 0.09f;
        private const float DIVIDER_TOP_WIDTH = 0.025f;
        private const float DIVIDER_NEAR_WIDTH_FRACTION = 0.1f;

        // How far the top of the divider rises above the top of the bar. The sloped sides are what give
        // the bevel, so the higher this is, the stronger it looks.
        private const float DIVIDER_HEIGHT = 0.035f;

        // The base of the divider is buried in the bar, relative to the center of the model's bounds
        // (the glowing strip is a little above that)
        private const float DIVIDER_BASE = 0.007f;

        private static readonly Color DIVIDER_COLOR = new Color(0.06f, 0.06f, 0.07f);
        private static readonly int _emissionColor = Shader.PropertyToID("_EmissionColor");

        // Shared by every kick note
        private static Material _dividerMaterial;

        /// <summary>
        /// Adds a divider to the kick note group at every boundary between the lanes. Does nothing if the
        /// group already has them, so it is safe to call every time a note is set up.
        /// </summary>
        public static void AddTo(NoteGroup kickGroup, int laneCount)
        {
            var groupTransform = kickGroup.transform;
            if (groupTransform.Find(CONTAINER_NAME) != null)
            {
                return;
            }

            var bar = kickGroup.GetComponentInChildren<MeshRenderer>(true);
            if (bar == null || !bar.TryGetComponent(out MeshFilter barFilter) || barFilter.sharedMesh == null)
            {
                return;
            }

            var material = GetDividerMaterial(bar);
            if (material == null)
            {
                return;
            }

            // The far end of the highway fades out based on the position of everything that is rendered. The
            // dividers stick up above the bar, so on screen they reach into the faded part behind it and
            // stay visible there. On this layer they are left out of that, and fade like what is behind them.
            var separators = new GameObject(CONTAINER_NAME) { layer = LayerMask.NameToLayer(FADE_EXCLUDE_LAYER) };
            separators.transform.SetParent(groupTransform, false);
            separators.AddComponent<MeshFilter>().sharedMesh =
                CreateMesh(laneCount, GetBoundsInSpaceOf(groupTransform, barFilter));

            // All of the dividers are one mesh, so a kick note only gets one extra renderer
            var separatorsRenderer = separators.AddComponent<MeshRenderer>();
            separatorsRenderer.sharedMaterial = material;
            separatorsRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            separatorsRenderer.receiveShadows = false;
        }

        // The model is rotated and scaled by its own transform, so every corner of its bounds gets
        // converted, not just the center and size
        private static Bounds GetBoundsInSpaceOf(Transform space, MeshFilter filter)
        {
            var toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var meshBounds = filter.sharedMesh.bounds;
            var bounds = new Bounds(toSpace.MultiplyPoint3x4(meshBounds.center), Vector3.zero);

            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                    (corner & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                    (corner & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
                bounds.Encapsulate(toSpace.MultiplyPoint3x4(point));
            }

            return bounds;
        }

        private static Mesh CreateMesh(int laneCount, Bounds barBounds)
        {
            var bottom = barBounds.center.y + DIVIDER_BASE;
            var top = barBounds.max.y + DIVIDER_HEIGHT;

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int lane = 1; lane < laneCount; lane++)
            {
                // The boundary between lane - 1 and lane, with the lanes evenly spread across the track
                var x = TrackPlayer.TRACK_WIDTH * ((float) lane / laneCount - 0.5f);

                // Notes travel towards the strike line, so the far edge of the bar is at its largest Z
                AddDivider(vertices, uvs, triangles, x, bottom, top, barBounds.max.z, barBounds.min.z);
            }

            var mesh = new Mesh { name = CONTAINER_NAME };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);

            // Every face has its own vertices, so the normals are flat
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            return mesh;
        }

        // A wedge with a flat top and sloped sides, tapering to a thin edge at the near end (-Z). It has no bottom
        // face, since that is always inside the bar, and no far face, since the camera never sees it.
        private static void AddDivider(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles,
            float x, float bottom, float top, float far, float near)
        {
            var farBase = DIVIDER_BASE_WIDTH / 2f;
            var farTop = DIVIDER_TOP_WIDTH / 2f;
            var nearBase = farBase * DIVIDER_NEAR_WIDTH_FRACTION;
            var nearTop = farTop * DIVIDER_NEAR_WIDTH_FRACTION;

            var baseLeftNear = new Vector3(x - nearBase, bottom, near);
            var baseRightNear = new Vector3(x + nearBase, bottom, near);
            var topLeftNear = new Vector3(x - nearTop, top, near);
            var topRightNear = new Vector3(x + nearTop, top, near);
            var baseLeftFar = new Vector3(x - farBase, bottom, far);
            var baseRightFar = new Vector3(x + farBase, bottom, far);
            var topLeftFar = new Vector3(x - farTop, top, far);
            var topRightFar = new Vector3(x + farTop, top, far);

            AddQuad(vertices, uvs, triangles, topLeftNear, topLeftFar, topRightFar, topRightNear);
            AddQuad(vertices, uvs, triangles, baseLeftNear, baseLeftFar, topLeftFar, topLeftNear);
            AddQuad(vertices, uvs, triangles, baseRightNear, topRightNear, topRightFar, baseRightFar);
            AddQuad(vertices, uvs, triangles, baseLeftNear, topLeftNear, topRightNear, baseRightNear);
        }

        // The corners have to go clockwise when seen from the front of the face, which is how Unity
        // decides which side of a triangle gets drawn
        private static void AddQuad(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var first = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            uvs.AddRange(new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) });
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        // A copy of the kick's metal material (its first one), so it keeps the same shader and distance
        // fade, but with its own dark color that never follows the color profile.
        private static Material GetDividerMaterial(MeshRenderer bar)
        {
            if (_dividerMaterial == null && bar.sharedMaterial != null)
            {
                _dividerMaterial = new Material(bar.sharedMaterial)
                {
                    name = "Kick Separator",
                    color = DIVIDER_COLOR,
                };
                _dividerMaterial.SetColor(_emissionColor, Color.black);
            }

            return _dividerMaterial;
        }
    }
}
