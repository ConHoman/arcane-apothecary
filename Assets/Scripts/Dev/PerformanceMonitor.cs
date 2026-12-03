using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Development tool: records how long every frame takes so we can check the game keeps up with the
// headset's refresh rate. Not placed in the scene - it's added at runtime only while testing, and
// read with PerformanceMonitor.Summary().
public class PerformanceMonitor : MonoBehaviour
{
    static PerformanceMonitor instance;
    readonly List<float> frameMs = new List<float>(20000);
    readonly List<double> gpuMs = new List<double>(20000);
    readonly FrameTiming[] timings = new FrameTiming[1];
    float refreshHz = 90f; // remembered while the headset is running (it's gone by the time Play mode stops)

    public static void Begin()
    {
        if (instance == null)
        {
            var go = new GameObject("Performance Monitor");
            DontDestroyOnLoad(go); // keep recording across a Restart
            instance = go.AddComponent<PerformanceMonitor>();
        }
        instance.frameMs.Clear();
        instance.gpuMs.Clear();
    }

    // Written to the project's Logs folder, so the results survive stopping Play mode
    const string ReportPath = "Logs/performance_report.txt";
    float nextSave;

    void OnDestroy() => Save(); // stopping Play mode destroys this object -> write the final report

    void Save()
    {
        if (frameMs.Count < 10) return;
        System.IO.File.WriteAllText(ReportPath, $"{System.DateTime.Now}\n{Summary()}");
    }

    void Update()
    {
        if (Time.realtimeSinceStartup > nextSave) { nextSave = Time.realtimeSinceStartup + 10f; Save(); }
        frameMs.Add(Time.unscaledDeltaTime * 1000f);
        float hz = CurrentRefreshRate();
        if (hz > 1f) refreshHz = hz;

        // GPU time per frame, if the platform reports it
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
            gpuMs.Add(timings[0].gpuFrameTime);
    }

    static readonly List<UnityEngine.XR.XRDisplaySubsystem> displays = new List<UnityEngine.XR.XRDisplaySubsystem>();

    // Ask the running XR display (the headset) for its refresh rate; 0 if there isn't one
    static float CurrentRefreshRate()
    {
        SubsystemManager.GetSubsystems(displays);
        foreach (var d in displays)
            if (d.running && d.TryGetDisplayRefreshRate(out float hz) && hz > 1f) return hz;
        return 0f;
    }

    public static string Summary()
    {
        if (instance == null || instance.frameMs.Count < 10) return "Not recording yet.";

        var ms = new List<float>(instance.frameMs);
        ms.RemoveRange(0, Mathf.Min(30, ms.Count / 10)); // skip the first frames (loading hitches)

        float refresh = instance.refreshHz;
        float budget = 1000f / refresh;

        // A truly dropped frame takes about two refreshes, so count frames well over budget
        double sum = 0; int dropped = 0; float worst = 0;
        foreach (var m in ms) { sum += m; if (m > budget * 1.5f) dropped++; if (m > worst) worst = m; }
        var sorted = new List<float>(ms); sorted.Sort();
        float p99 = sorted[Mathf.Clamp((int)(sorted.Count * 0.99f), 0, sorted.Count - 1)];
        float avg = (float)(sum / ms.Count);

        var sb = new StringBuilder();
        sb.AppendLine($"Recorded {sum / 1000.0:F0}s, {ms.Count} frames");
        sb.AppendLine($"Headset refresh {refresh:F0} Hz -> budget {budget:F1} ms/frame");
        sb.AppendLine($"Average {avg:F1} ms ({1000f / avg:F0} fps), slowest 1% {p99:F1} ms, worst {worst:F1} ms");
        sb.AppendLine($"Dropped frames (over 1.5x budget): {dropped} ({100f * dropped / ms.Count:F2}%)");
        if (instance.gpuMs.Count > 0)
        {
            double g = 0; foreach (var v in instance.gpuMs) g += v;
            sb.AppendLine($"GPU average {g / instance.gpuMs.Count:F1} ms");
        }
        return sb.ToString();
    }
}
