using System;
using System.Runtime.InteropServices;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using PitchAnalyzer.Core.Models;
using UnityEngine;

[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace PitchAnalyzer.Unity.Pose
{
    internal sealed class NativePoseBackend : IMediaPipePoseBackend
    {
        private readonly PoseLandmarker task;
        private readonly PoseMode mode;
        private PoseLandmarkerResult result = PoseLandmarkerResult.Alloc(1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => MediaPipePoseService.Factory = (bytes, settings) => new NativePoseBackend(bytes, settings);

        private NativePoseBackend(byte[] model, MediaPipeConfiguration settings)
        {
            mode = settings.Mode;
            var options = new PoseLandmarkerOptions(new BaseOptions(BaseOptions.Delegate.CPU, modelAssetBuffer: model),
                mode == PoseMode.Image ? RunningMode.IMAGE : RunningMode.VIDEO, numPoses: 1,
                minPoseDetectionConfidence: settings.Confidence, minPosePresenceConfidence: settings.Confidence,
                minTrackingConfidence: settings.Confidence, outputSegmentationMasks: false);
            task = PoseLandmarker.CreateFromOptions(options);
        }

        public PoseFrame Detect(byte[] rgba, int width, int height, PoseImageFile frame, long milliseconds)
        {
            var pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try
            {
                using var image = new Mediapipe.Image(ImageFormat.Types.Format.Srgba, width, height,
                    checked(width * 4), pin.AddrOfPinnedObject(), IgnoreBuffer);
                bool found = mode == PoseMode.Image ? task.TryDetect(image, null, ref result) :
                    task.TryDetectForVideo(image, milliseconds, null, ref result);
                return found ? MediaPipeLandmarkMapper.Map(result, frame) :
                    PoseFrameConverter.Create(frame.Number, frame.Seconds);
            }
            finally { pin.Free(); }
        }

        private static readonly ImageFrame.Deleter IgnoreBuffer = Ignore;
        [AOT.MonoPInvokeCallback(typeof(ImageFrame.Deleter))]
        private static void Ignore(IntPtr _) { }

        public void Dispose() => ((IDisposable)task).Dispose();
    }
}
