namespace PitchAnalyzer.Unity.Pose
{
    // MediaPipe Pose topology, Copyright 2021 The MediaPipe Authors.
    // Apache-2.0; see LICENSE-MediaPipe.txt and upstream pose_connections.py at v0.10.22.
    internal static class PoseConnectionMap
    {
        public static readonly (int a, int b)[] Edges =
        {
            (0,1),(1,2),(2,3),(3,7),(0,4),(4,5),(5,6),(6,8),(9,10),(11,12),
            (11,13),(13,15),(15,17),(15,19),(15,21),(17,19),
            (12,14),(14,16),(16,18),(16,20),(16,22),(18,20),
            (11,23),(12,24),(23,24),(23,25),(24,26),(25,27),(26,28),
            (27,29),(28,30),(29,31),(30,32),(27,31),(28,32)
        };

        public static bool IsLeft(int id) => id >= 1 && id <= 3 || id == 7 || id == 9 || id >= 11 && id % 2 == 1;
    }
}
