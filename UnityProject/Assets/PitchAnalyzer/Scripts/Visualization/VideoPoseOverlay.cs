using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Unity.Pose;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    internal sealed class OrientedVideoImage : RawImage, UnityEngine.EventSystems.IPointerClickHandler
    {
        public int Rotation { private get; set; }
        public bool Mirror { private get; set; }

        public System.Action<Vector2> PickPoint { get; set; }

        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (PickPoint == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform, eventData.position, eventData.pressEventCamera, out var local)) return;
            var rect = rectTransform.rect;
            if (rect.Contains(local))
                PickPoint(new Vector2((local.x - rect.xMin) / rect.width, (rect.yMax - local.y) / rect.height));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = GetPixelAdjustedRect();
            Vertex(0, 1); Vertex(0, 0); Vertex(1, 0); Vertex(1, 1);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);

            void Vertex(float x, float y)
            {
                var sample = PoseSkeletonRenderer.Orient(x, y, (360 - Rotation) % 360, false);
                if (Mirror) sample = PoseSkeletonRenderer.Orient(1 - x, y, (360 - Rotation) % 360, false);
                mesh.AddVert(new Vector3(area.xMin + x * area.width, area.yMax - y * area.height),
                    color, new Vector2(sample.x, 1 - sample.y));
            }
        }
    }

    internal sealed class VideoPoseOverlay : MaskableGraphic
    {
        private readonly PoseLandmark[] joints = new PoseLandmark[33];
        private readonly Vector2[] points = new Vector2[33];
        private PoseFrame frame;
        private int rotation;
        private bool mirror;

        public void Show(PoseFrame value, int clockwise, bool reflected)
        {
            if (frame == value && rotation == clockwise && mirror == reflected) return;
            frame = value;
            rotation = clockwise;
            mirror = reflected;
            SetVerticesDirty();
        }

        public System.Action<Vector2> PickPoint { get; set; }

        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (PickPoint == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform, eventData.position, eventData.pressEventCamera, out var local)) return;
            var rect = rectTransform.rect;
            if (rect.Contains(local))
                PickPoint(new Vector2((local.x - rect.xMin) / rect.width, (rect.yMax - local.y) / rect.height));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (frame == null) return;
            System.Array.Clear(joints, 0, joints.Length);
            Rect area = GetPixelAdjustedRect();
            foreach (var landmark in frame.ImageLandmarks)
            {
                int id = landmark.Number;
                if (id < 0 || id >= joints.Length || !LandmarkRenderer.InImage(landmark)) continue;
                joints[id] = landmark;
                var p = PoseSkeletonRenderer.Orient((float)landmark.X, (float)landmark.Y, rotation, mirror);
                points[id] = new Vector2(area.xMin + p.x * area.width, area.yMax - p.y * area.height);
            }

            Color JointColor(int i) => LandmarkRenderer.IsLow(joints[i], .5f) ? LandmarkRenderer.Low : LandmarkRenderer.Side(i);
            foreach (var edge in PoseConnectionMap.Edges)
            {
                if (joints[edge.a] == null || joints[edge.b] == null) continue;
                var a = points[edge.a];
                var b = points[edge.b];
                var direction = (b - a).normalized;
                var side = new Vector2(-direction.y, direction.x) * 1.6f;
                var tint = JointColor(edge.a) == LandmarkRenderer.Low || JointColor(edge.b) == LandmarkRenderer.Low
                    ? LandmarkRenderer.Low : Color.Lerp(JointColor(edge.a), JointColor(edge.b), .5f);
                AddQuad(mesh, a - side, a + side, b + side, b - side, tint);
            }
            for (int i = 0; i < joints.Length; i++)
            {
                if (joints[i] == null) continue;
                var p = points[i];
                AddQuad(mesh, p + new Vector2(-3, -3), p + new Vector2(-3, 3),
                    p + new Vector2(3, 3), p + new Vector2(3, -3), JointColor(i));
            }
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
