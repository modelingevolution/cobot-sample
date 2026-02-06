using Microsoft.Extensions.Logging;
using ModelingEvolution.Drawing;
using RocketWelder.SDK.Automation;
namespace RocketWelder.Cobot;

/// <summary>
/// Surface B program: Calibration and welding for simple line path (surB1 -> surB2)
/// 3 calibration points: surBcal1, surBcal2 (vertical edges -> Y), surBcal3 (horizontal edge -> X)
/// </summary>
public class SurfaceBProgram : IRobotProgram
{
    private readonly IProgramContext _ctx;

    // Velocities (matching Lua program)
    private const float ApproachVelocity = 100f;
    private const float CalibrationVelocity = 50f;
    private const float WeldingVelocity = 20f;

    // Key point names
    private const string KP_CAL1 = "surBcal1";
    private const string KP_CAL2 = "surBcal2";
    private const string KP_CAL3 = "surBcal3";
    private const string CAL_PIXELS_PER_MM = "surB_pixelsPerMm";

    private const double DefaultPixelsPerMm = 41.0;

    public SurfaceBProgram(IProgramContext ctx)
    {
        _ctx = ctx;
        using var h = _ctx.Segmentation.GetLatest();
        
    }

    
    public Task ExecuteAsync(CancellationToken ct = default)
    {
        _ctx.Logger.LogInformation("SURFACE B - SCAN AND WELD");
        _ctx.Cobot.ResetAllErrors();
        
        // Get teaching points
        var testStart = _ctx.Cobot.GetTeachingPoint("testStart");
        var surBcal1 = _ctx.Cobot.GetTeachingPoint("surBcal1");
        var surBcal2 = _ctx.Cobot.GetTeachingPoint("surBcal2");
        var surBcal3 = _ctx.Cobot.GetTeachingPoint("surBcal3");
        var surB1 = _ctx.Cobot.GetTeachingPoint("surB1");
        var surB2 = _ctx.Cobot.GetTeachingPoint("surB2");

        // Phase 1: Move to start
        _ctx.Logger.LogInformation("[PHASE 1] Moving to start position...");
        _ctx.Cobot.MoveLin(testStart, velocity: ApproachVelocity);

        // Phase 2: Scan key points
        _ctx.Logger.LogInformation("[PHASE 2] SCANNING KEY POINTS");

        _ctx.Cobot.MoveLin(surBcal1, velocity: CalibrationVelocity);
        Thread.Sleep(1500);
        var scan1 = _ctx.ImageProcessor.GetKeyPoint();
        _ctx.Logger.LogInformation("  surBcal1 (Y): ({X:F2}, {Y:F2})", scan1.X, scan1.Y);

        _ctx.Cobot.MoveLin(surBcal2, velocity: CalibrationVelocity);
        Thread.Sleep(1500);
        var scan2 = _ctx.
        _ctx.Logger.LogInformation("  surBcal2 (Y): ({X:F2}, {Y:F2})", scan2.X, scan2.Y);

        _ctx.Cobot.MoveLin(surBcal3, velocity: CalibrationVelocity);
        Thread.Sleep(1500);
        var scan3 = _ctx.ImageProcessor.GetKeyPoint();
        _ctx.Logger.LogInformation("  surBcal3 (X): ({X:F2}, {Y:F2})", scan3.X, scan3.Y);

        // Phase 3: Compute corrections
        _ctx.Logger.LogInformation("[PHASE 3] COMPUTING CORRECTIONS");

        var rp1 = _ctx.KeyPointStore[KP_CAL1];
        var rp3 = _ctx.KeyPointStore[KP_CAL3];
        var pixelsPerMm = _ctx.CalibrationStore[CAL_PIXELS_PER_MM];

        const double THRESHOLD_PX = 10.0;

        // Robot Y correction: scan 1 (surBcal1, vertical edge)
        double deltaY = scan1.X - rp1.X;
        double correctionY = Math.Abs(deltaY) >= THRESHOLD_PX ? -deltaY / pixelsPerMm : 0;

        // Robot X correction: scan 3 (surBcal3, horizontal edge)
        double deltaX = scan3.X - rp3.X;
        double correctionX = Math.Abs(deltaX) >= THRESHOLD_PX ? -deltaX / pixelsPerMm : 0;

        _ctx.Logger.LogInformation("Simple translation correction (threshold={Threshold}px):", THRESHOLD_PX);
        _ctx.Logger.LogInformation("  Y scan: {DeltaY:F1} px -> {CorrY:F3} mm", deltaY, correctionY);
        _ctx.Logger.LogInformation("  X scan: {DeltaX:F1} px -> {CorrX:F3} mm", deltaX, correctionX);

        // Apply corrections to welding points
        var correctedSurB1 = new Pose3<double>(
            surB1.X + correctionX, surB1.Y + correctionY, surB1.Z,
            surB1.Rx, surB1.Ry, surB1.Rz);
        var correctedSurB2 = new Pose3<double>(
            surB2.X + correctionX, surB2.Y + correctionY, surB2.Z,
            surB2.Rx, surB2.Ry, surB2.Rz);

        _ctx.Logger.LogInformation("Corrections applied:");
        _ctx.Logger.LogInformation("  surB1: dX={DX:F3}mm, dY={DY:F3}mm", correctionX, correctionY);
        _ctx.Logger.LogInformation("  surB2: dX={DX:F3}mm, dY={DY:F3}mm", correctionX, correctionY);

        if (dryRun)
        {
            _ctx.Logger.LogInformation("DRY RUN - skipping welding execution");
            return Task.CompletedTask;
        }

        // Return to start before welding
        _ctx.Logger.LogInformation("Returning to start position...");
        _ctx.Cobot.MoveLin(testStart, velocity: ApproachVelocity);

        // Phase 4: Execute welding path
        _ctx.Logger.LogInformation("[PHASE 4] EXECUTE WELDING PATH");

        _ctx.Logger.LogInformation("[1/4] Moving to testStart (v=100)...");
        _ctx.Cobot.MoveLin(testStart, velocity: ApproachVelocity);

        _ctx.Logger.LogInformation("[2/4] Moving to surB1 (v=50)...");
        _ctx.Cobot.MoveLin(correctedSurB1, velocity: CalibrationVelocity);

        _ctx.Logger.LogInformation("[3/4] Moving to surB2 (v=20, welding)...");
        _ctx.Cobot.MoveLin(correctedSurB2, velocity: WeldingVelocity);

        _ctx.Logger.LogInformation("[4/4] Returning to testStart (v=100)...");
        _ctx.Cobot.MoveLin(testStart, velocity: ApproachVelocity);

        _ctx.Logger.LogInformation("=".PadRight(60, '='));
        _ctx.Logger.LogInformation("       SURFACE B WELD COMPLETED!");
        _ctx.Logger.LogInformation("=".PadRight(60, '='));

        return Task.CompletedTask;
    }
}
