using System.Diagnostics;
using System.Text.Json;

internal static class VideoImport
{
    private const int MaxUpload = 30*1024*1024;

    internal static Task<IResult> Read(HttpRequest request, string repo, CancellationToken cancellationToken) =>
        WithUpload<IResult>(request,async (video,folder,_,token)=>
        {
            var (pose,ball)=await Extract(video,folder,repo,token);
            return Results.Json(new {pose,ball});
        },cancellationToken);

    internal static async Task<T> WithUpload<T>(HttpRequest request,Func<string,string,string,CancellationToken,Task<T>> action,CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType) throw new InvalidDataException("Select a video file.");
        var form = await request.ReadFormAsync(cancellationToken);
        var upload = form.Files.GetFile("video");
        if (upload == null || upload.Length <= 0 || upload.Length > MaxUpload)
            throw new InvalidDataException("Select a single pitch clip up to 30 MiB.");
        var folder = Directory.CreateTempSubdirectory("pitchanalyzer-");
        try
        {
            string video = Path.Combine(folder.FullName,"input.video");
            await using (var stream=File.Create(video)) await upload.CopyToAsync(stream,cancellationToken);
            return await action(video,folder.FullName,upload.FileName,cancellationToken);
        }
        finally { folder.Delete(recursive:true); }
    }

    internal static string ModelPath()
    {
        string? model = Environment.GetEnvironmentVariable("PITCHANALYZER_POSE_MODEL");
        if (string.IsNullOrWhiteSpace(model) || !File.Exists(model))
            throw new InvalidDataException("Set PITCHANALYZER_POSE_MODEL to an existing MediaPipe Pose Landmarker .task file or supply pose JSON.");
        return Path.GetFullPath(model);
    }

    internal static async Task<(JsonElement Pose,JsonElement Ball)> Extract(string video,string folder,string repo,CancellationToken cancellationToken)
    {
            var model=ModelPath();
            var python = Environment.GetEnvironmentVariable("PITCHANALYZER_PYTHON") ?? "python";
            var start = new ProcessStartInfo(python) { WorkingDirectory=Path.Combine(repo,"python"), UseShellExecute=false,
                RedirectStandardError=true, RedirectStandardOutput=true, CreateNoWindow=true };
            foreach (string arg in new[] {"-m","ball_tracking.dashboard_video",video,model,folder})
                start.ArgumentList.Add(arg);
            Process process;
            try { process = Process.Start(start) ?? throw new InvalidDataException("Unable to start Python video analysis."); }
            catch (System.ComponentModel.Win32Exception e) { throw new InvalidDataException("Configure PITCHANALYZER_PYTHON to a Python executable.", e); }
            using (process)
            using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                var stderr=process.StandardError.ReadToEndAsync();
                var stdout=process.StandardOutput.ReadToEndAsync();
                try { await process.WaitForExitAsync(timeout.Token); }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited) process.Kill(entireProcessTree:true);
                    await process.WaitForExitAsync();
                    throw new InvalidDataException("Video analysis canceled or timed out. Trim the clip and retry.");
                }
                await stdout;
                string error=await stderr;
                if (process.ExitCode != 0)
                    throw new InvalidDataException(error.Contains("ModuleNotFoundError",StringComparison.Ordinal) ?
                        "Configure Python with the ball tracking dependencies and MediaPipe Tasks." :
                        "Video decode or pose extraction failed. Check the model, clip format, frame count and presentation timestamps.");
            }
            using var pose=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"pose.json"),cancellationToken));
            using var ball=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"ball.json"),cancellationToken));
            return (pose.RootElement.Clone(),ball.RootElement.Clone());
    }
}
