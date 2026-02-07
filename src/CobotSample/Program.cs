using BlazorBlaze.VectorGraphics;
using Microsoft.Extensions.Logging;
using ModelingEvolution.Drawing;
using RocketWelder.SDK.Automation;
using RocketWelder.SDK.Graphics;

namespace CobotSample;

[Program("Ball Tracker", Description = "Tracks ball centroid from segmentation and draws overlay")]
public class BallTracker : IProgram
{
    public async Task ExecuteAsync(IProgramContext ctx, CancellationToken ct = default)
    {
        var log = ctx.Logger;
        var fps = 30;
        var duration = TimeSpan.FromSeconds(30);

        log.LogInformation("Ball Tracker started — {Fps} fps for {Duration}s", fps, duration.TotalSeconds);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(duration);

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1000.0 / fps));

        var green = new RgbColor(0, 255, 0);
        var white = new RgbColor(255, 255, 255);
        int frame = 0;

        try
        {
            while (await timer.WaitForNextTickAsync(timeout.Token))
            {
                frame++;

                if (!ctx.Segmentation.HasData())
                {
                    // No segmentation data yet — draw "waiting" text
                    using var ui = ctx.Ui.CreateWriter();
                    var layer = ui[0];
                    layer.SetFontSize(24);
                    layer.SetFontColor(white);
                    layer.DrawText("Waiting for segmentation...", 20, 40);
                    continue;
                }

                using var seg = ctx.Segmentation.GetLatest();
                using var ui2 = ctx.Ui.CreateWriter();
                var gfx = ui2[0];
                
                gfx.SetStroke(green);
                gfx.SetThickness(2);
                gfx.SetFontSize(16);
                gfx.SetFontColor(green);

                for (int i = 0; i < seg.Instances.Length; i++)
                {
                    var instance = seg.Instances[i];
                    if (instance.Points.Length < 3)
                        continue;

                    var polygon = instance.ToPolygon();
                    var centroid = polygon.Centroid();
                    int cx = (int)centroid.X;
                    int cy = (int)centroid.Y;

                    // Draw centroid marker
                    
                    gfx.DrawLine(cx - 10, cy, cx + 10, cy);
                    gfx.DrawLine(cx, cy - 10, cx, cy + 10);

                    // Draw coordinates text
                    gfx.DrawText($"({cx}, {cy})", cx + 12, cy - 4);

                    // Draw the polygon outline too
                    gfx.Draw(polygon);
                }

                if (frame % 30 == 0)
                    log.LogInformation("Frame {Frame}, instances: {Count}", frame, seg.Instances.Length);
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            // Normal timeout — not external cancellation
        }

        log.LogInformation("Ball Tracker finished — {Frames} frames rendered", frame);
    }
}
