using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PitchAnalyzer.Unity.Pose
{
    internal static class RawVideoFrameReader
    {
        // A pipe read may end anywhere inside a frame. EOF is valid only on its boundary.
        public static async Task<bool> ReadAsync(Stream stream, byte[] frame, CancellationToken token)
        {
            int offset = 0;
            while (offset < frame.Length)
            {
                token.ThrowIfCancellationRequested();
                int bytes;
                try { bytes = await stream.ReadAsync(frame, offset, frame.Length - offset, token).ConfigureAwait(false); }
                catch (IOException) when (token.IsCancellationRequested) { throw new OperationCanceledException(token); }
                token.ThrowIfCancellationRequested();
                if (bytes == 0)
                {
                    if (offset == 0) return false;
                    throw new InvalidDataException("FFmpeg가 불완전한 RGBA 프레임을 반환했습니다.");
                }
                offset += bytes;
            }
            return true;
        }
    }
}
