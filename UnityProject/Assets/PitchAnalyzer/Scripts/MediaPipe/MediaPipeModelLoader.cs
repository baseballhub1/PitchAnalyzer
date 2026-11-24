using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class MediaPipeModelLoader
    {
        private readonly Dictionary<PoseModel, byte[]> cache = new Dictionary<PoseModel, byte[]>();

        // Call from Unity's main thread. The cache belongs to a controller, not a tracking session.
        public async Task<byte[]> LoadAsync(PoseModel model, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (cache.TryGetValue(model, out var bytes)) return bytes;
            string file = "pose_landmarker_" + model.ToString().ToLowerInvariant() + ".task";
            string root = Application.streamingAssetsPath;
            if (root.Contains("://") || root.StartsWith("jar:", StringComparison.Ordinal))
            {
                using var request = UnityWebRequest.Get(root.TrimEnd('/') + "/Models/" + file);
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (token.IsCancellationRequested) { request.Abort(); token.ThrowIfCancellationRequested(); }
                    await Task.Yield();
                }
                if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
                bytes = request.downloadHandler.data;
            }
            else
            {
                bytes = await File.ReadAllBytesAsync(Path.Combine(root, "Models", file), token);
            }
            token.ThrowIfCancellationRequested();
            if (bytes.Length == 0) throw new InvalidDataException("모델 파일이 비어 있습니다.");
            cache[model] = bytes;
            return bytes;
        }
    }
}
