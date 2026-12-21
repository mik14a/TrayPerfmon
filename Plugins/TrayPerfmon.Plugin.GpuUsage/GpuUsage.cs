using System;
using System.Collections.Generic;
using System.ComponentModel.Plugin;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace TrayPerfmon.Plugin.GpuUsage
{
    [Plugin("GpuUsage", "GPU engine utilization by engtype (sum of instances)")]
    public partial class GpuUsage : NotifyIconPlugin
    {
        /// <summary>Adapter key matching GPU Engine instances (e.g. luid_0x..._phys_0).</summary>
        public string AdapterInstance { get; set; }
        /// <summary>DXGI adapter description.</summary>
        public string GpuName { get; set; } = "GPU";
        /// <summary>Engine type suffix (e.g. 3D, Copy, Compute 0) — Task Manager style.</summary>
        public string EngineType { get; set; }
        // Dark-editor palette (Dracula accents — higher contrast than One Dark).
        public string Low { get; set; } = "#50fa7b";
        public string Middle { get; set; } = "#8be9fd";
        public string High { get; set; } = "#fa50cf";
        public string Fill { get; set; } = "#08000000";

        protected override string BalloonTipText => $"{GpuName} [{EngineType}]: {Percent:0.0}%";
        protected float Percent { get; private set; }
        protected override bool HasSettings => true;

        const int FramesPerSecond = 15;
        const int RefreshInstanceMs = 1000;
        // Underdamped spring → needle overshoots the target then settles.
        // Analytic step (not explicit Euler) — ω≈22 blew up at 15 fps and NaN'd the needle.
        const float NeedleOmega = 10f;
        const float NeedleZeta = 0.48f;
        const float NeedleOvershootPad = 12f; // allow past 0/100 so bounce reads; draw still clamps to arc
        // Bottom gap (degrees); usable sweep is the rest of the circle.
        const float GapDegrees = 45f;
        const float SweepDegrees = 360f - GapDegrees;
        const float StartAngle = 90f + GapDegrees / 2f; // left edge of the gap
        const string EngTypeMarker = "_engtype_";

        public GpuUsage()
            : base(1000 / FramesPerSecond) {
        }

        protected override void ApplySettings() {
            var adapters = GpuInfo.GetGpuAdapters();
            // No DXGI adapters is possible (driver/VM). Counters-only fallback leaves AdapterInstance as-is.
            if (adapters.Count > 0) {
                var gpu = string.IsNullOrEmpty(AdapterInstance)
                    ? adapters.First()
                    : adapters.FirstOrDefault(g => g.InstanceName == AdapterInstance) ?? adapters.First();
                AdapterInstance = gpu.InstanceName;
                GpuName = gpu.Name;
            } else {
                GpuName = string.IsNullOrEmpty(AdapterInstance) ? "GPU" : AdapterInstance;
            }

            var instances = GetEngineInstances();
            var types = GetEngineTypes(instances, AdapterInstance);
            // First run, stale saved type, or adapter fallback to a GPU without this engtype.
            if (string.IsNullOrEmpty(EngineType)
                || !types.Contains(EngineType, StringComparer.OrdinalIgnoreCase)) {
                EngineType = PreferEngineType(types);
            }

            ClearCounters();
            _lastRefresh = DateTime.MinValue;
            SyncCounters(instances);

            foreach (var range in _range) {
                range.Value.Dispose();
            }
            _fill?.Dispose();
            var converter = new ColorConverter();
            _range = [
                new(50, new SolidBrush((Color)converter.ConvertFrom(Low))),
                new(75, new SolidBrush((Color)converter.ConvertFrom(Middle))),
                new(100, new SolidBrush((Color)converter.ConvertFrom(High)))
            ];
            _fill = new SolidBrush((Color)converter.ConvertFrom(Fill));
        }

        protected override void Clear(Graphics graphics) {
            // Corners stay fully transparent; disc paints its own body (same as MemoryMeter).
            graphics.Clear(Color.Transparent);
        }

        protected override void Draw(Graphics graphics) {
            RefreshCountersIfNeeded();

            // Instances die with their process — NextValue can throw.
            var sum = 0f;
            var dead = new List<string>();
            foreach (var pair in _counters) {
                try {
                    sum += pair.Value.NextValue();
                } catch {
                    dead.Add(pair.Key);
                }
            }
            foreach (var key in dead) {
                _counters[key].Dispose();
                _counters.Remove(key);
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var size = IconSize;
            Percent = Math.Clamp(sum, 0f, 100f);
            StepNeedle(Percent, 1f / FramesPerSecond);

            var display = Math.Clamp(_needle, 0f, 100f);
            var bounds = new RectangleF(0, 0, size - 1, size - 1);
            var cx = bounds.X + bounds.Width / 2f;
            var cy = bounds.Y + bounds.Height / 2f;
            var radius = Math.Min(bounds.Width, bounds.Height) / 2f;

            // SourceCopy punches a clean circular alpha plate; then SourceOver draws the needle on it.
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.FillEllipse(_fill, bounds);
            graphics.CompositingMode = CompositingMode.SourceOver;

            using (var trackPen = new Pen(Color.FromArgb(64, 255, 255, 255), 1.25f)) {
                graphics.DrawArc(trackPen, bounds, StartAngle, SweepDegrees);
            }

            var brush = BrushFor(display);
            var sweep = SweepDegrees * (display / 100f);
            if (0f < sweep) {
                using var heatPen = new Pen(brush.Color, 1.25f);
                graphics.DrawArc(heatPen, bounds, StartAngle, sweep);
            }
            var angleDeg = StartAngle + sweep;
            var angleRad = angleDeg * MathF.PI / 180f;
            var tipX = cx + radius * 0.88f * MathF.Cos(angleRad);
            var tipY = cy + radius * 0.88f * MathF.Sin(angleRad);
            using (var needlePen = new Pen(brush.Color, 1.5f) {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            }) {
                graphics.DrawLine(needlePen, cx, cy, tipX, tipY);
            }
            var hub = 1.4f;
            graphics.FillEllipse(brush, cx - hub, cy - hub, hub * 2f, hub * 2f);
        }

        void StepNeedle(float target, float dt) {
            // Closed-form underdamped step toward a held target — stable at tray tick rates.
            // x = target + e^(-ζωt) (δ cos ωd t + ((v0+ζωδ)/ωd) sin ωd t)
            var omega = NeedleOmega;
            var zeta = NeedleZeta;
            var wd = omega * MathF.Sqrt(MathF.Max(1e-6f, 1f - zeta * zeta));
            var delta = _needle - target;
            var exp = MathF.Exp(-zeta * omega * dt);
            var cos = MathF.Cos(wd * dt);
            var sin = MathF.Sin(wd * dt);
            var coeff = (_needleVelocity + zeta * omega * delta) / wd;
            _needle = target + exp * (delta * cos + coeff * sin);
            _needleVelocity = exp * (
                -zeta * omega * (delta * cos + coeff * sin)
                + (-delta * wd * sin + coeff * wd * cos));

            if (!float.IsFinite(_needle) || !float.IsFinite(_needleVelocity)) {
                _needle = target;
                _needleVelocity = 0f;
            }
            _needle = Math.Clamp(_needle, -NeedleOvershootPad, 100f + NeedleOvershootPad);
        }

        SolidBrush BrushFor(float value) {
            foreach (var range in _range) {
                if (value <= range.Key) {
                    return (SolidBrush)range.Value;
                }
            }
            return (SolidBrush)_range[^1].Value;
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                ClearCounters();
                foreach (var range in _range) {
                    range.Value.Dispose();
                }
                _fill?.Dispose();
            }
            base.Dispose(disposing);
        }

        void RefreshCountersIfNeeded() {
            var now = DateTime.UtcNow;
            if ((now - _lastRefresh).TotalMilliseconds < RefreshInstanceMs) {
                return;
            }
            _lastRefresh = now;
            SyncCounters(GetEngineInstances());
        }

        void SyncCounters(string[] instances) {
            // ApplySettings always leaves EngineType non-empty; AdapterInstance may be empty if no GPU at all.
            var matched = string.IsNullOrEmpty(AdapterInstance)
                ? []
                : MatchInstances(instances, AdapterInstance, EngineType);
            var wanted = new HashSet<string>(matched, StringComparer.Ordinal);

            var remove = _counters.Keys.Where(key => !wanted.Contains(key)).ToArray();
            foreach (var key in remove) {
                _counters[key].Dispose();
                _counters.Remove(key);
            }

            foreach (var instance in matched) {
                if (_counters.ContainsKey(instance)) continue;
                try {
                    // Race: instance can vanish between GetInstanceNames and ctor.
                    _counters[instance] = new PerformanceCounter("GPU Engine", "Utilization Percentage", instance, true);
                } catch {
                }
            }

            static string[] MatchInstances(IEnumerable<string> instances, string adapterInstance, string engineType) {
                var suffix = EngTypeMarker + engineType;
                return [.. instances.Where(i =>
                i.Contains(adapterInstance, StringComparison.Ordinal) &&
                i.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))];
            }
        }

        void ClearCounters() {
            foreach (var counter in _counters.Values) {
                counter.Dispose();
            }
            _counters.Clear();
        }

        readonly Dictionary<string, PerformanceCounter> _counters = new(StringComparer.Ordinal);

        DateTime _lastRefresh;
        KeyValuePair<int, Brush>[] _range = [];
        Brush _fill;
        float _needle;
        float _needleVelocity;
    }
}
