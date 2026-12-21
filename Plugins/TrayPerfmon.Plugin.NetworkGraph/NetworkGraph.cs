using System;
using System.ComponentModel.Plugin;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text.Humanize;

namespace TrayPerfmon.Plugin.NetworkGraph
{
    [Plugin("NetworkMeter", "Network send / receive rate")]
    public partial class NetworkMeter : NotifyIconPlugin
    {
        /// <summary>The PerformanceCounter instance name for the Network Interface category (NIC description).</summary>
        public string InstanceName { get; set; }
        // Dark-editor palette (Dracula accents — higher contrast than One Dark).
        public string Low { get; set; } = "#50fa7b";
        public string Middle { get; set; } = "#f1fa8c";
        public string High { get; set; } = "#ff5555";
        public string Fill { get; set; } = "#08000000";

        protected override string BalloonTipText {
            get {
                var receive = ((long)_receive).ToString(Multiple.Binary);
                var send = ((long)_send).ToString(Multiple.Binary);
                return $"[{InstanceName}] Receive / Send: {receive}/s / {send}/s";
            }
        }
        protected override bool HasSettings => true;

        const int FramesPerSecond = 15;
        // EMA weight of the newest sample; the meter does not scroll, so smoothing beats raw rates.
        const float Alpha = 0.1f;
        // Log-scale floor: idle traffic still lights a sliver, never takes log of zero.
        const float ScaleFloor = 1024f; // 1 KiB/s
        // Used when Current Bandwidth is 0 (disconnected NIC, some virtual adapters).
        const float ScaleCeilingFallback = 100f * 1024f * 1024f; // 100 MiB/s

        public NetworkMeter()
            : base(1000 / FramesPerSecond) {
        }

        protected override void ApplySettings() {
            var instance = InstanceName ?? GetInstances().FirstOrDefault() ?? "_Total";
            InstanceName = instance;
            foreach (var counter in _performanceCounter) {
                counter.Dispose();
            }
            _bandwidth?.Dispose();
            _performanceCounter = [
                new PerformanceCounter("Network Interface", "Bytes Received/sec", instance, true),
                new PerformanceCounter("Network Interface", "Bytes Sent/sec", instance, true),
            ];
            _bandwidth = new PerformanceCounter("Network Interface", "Current Bandwidth", instance, true);
            foreach (var brush in _heat) {
                brush.Dispose();
            }
            _track?.Dispose();
            var converter = new ColorConverter();
            var low = (Color)converter.ConvertFrom(Low);
            _heat = [
                new SolidBrush(low),
                new SolidBrush((Color)converter.ConvertFrom(Middle)),
                new SolidBrush((Color)converter.ConvertFrom(High))
            ];
            _track = new SolidBrush(Color.FromArgb(low.A, low.R * 3 / 10, low.G * 3 / 10, low.B * 3 / 10));
            _fill = (Color)converter.ConvertFrom(Fill);
            _seeded = false;
        }

        protected override void Clear(Graphics graphics) {
            graphics.Clear(_fill);
        }

        protected override void Draw(Graphics graphics) {
            var value = _performanceCounter.Select(counter => counter.NextValue()).ToArray();
            _receive = value[0];
            _send = value[1];

            var size = IconSize;
            const int gap = 1;
            var rowHeight = (size - gap) / 2;
            var bandwidthBits = _bandwidth.NextValue();
            var ceiling = bandwidthBits > 0f ? bandwidthBits / 8f : ScaleCeilingFallback;
            ceiling = Math.Max(ceiling, ScaleFloor * 2f);

            var receiveLevel = MeterLevel(_receive, ceiling);
            var sendLevel = MeterLevel(_send, ceiling);
            _receiveMeter = _seeded ? _receiveMeter + Alpha * (receiveLevel - _receiveMeter) : receiveLevel;
            _sendMeter = _seeded ? _sendMeter + Alpha * (sendLevel - _sendMeter) : sendLevel;
            _seeded = true;

            DrawMeter(0, _receiveMeter, rowHeight);
            DrawMeter(rowHeight + gap, _sendMeter, size - (rowHeight + gap));

            void DrawMeter(int y, float level, int height) {
                var lit = (int)Math.Round(level * size);
                var brush = level <= 0.5f ? _heat[0] : level <= 0.75f ? _heat[1] : _heat[2];
                graphics.FillRectangle(_track, 0, y, size, height);
                if (0 < lit) {
                    graphics.FillRectangle(brush, 0, y, lit, height);
                }
            }

            static float MeterLevel(float bytesPerSecond, float ceiling) {
                if (bytesPerSecond <= 0f) {
                    return 0f;
                }
                var sample = Math.Max(bytesPerSecond, ScaleFloor);
                var t = (float)((Math.Log10(sample) - Math.Log10(ScaleFloor)) / (Math.Log10(ceiling) - Math.Log10(ScaleFloor)));
                return Math.Clamp(t, 0f, 1f);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                foreach (var counter in _performanceCounter) {
                    counter.Dispose();
                }
                _bandwidth?.Dispose();
                foreach (var brush in _heat) {
                    brush.Dispose();
                }
                _track?.Dispose();
            }
            base.Dispose(disposing);
        }

        static string[] GetInstances() {
            try {
                return new PerformanceCounterCategory("Network Interface").GetInstanceNames();
            } catch {
                return [];
            }
        }

        float _receive;
        float _send; // Cached values for balloon tip text; updated in Draw().
        float _receiveMeter;
        float _sendMeter;
        bool _seeded;

        PerformanceCounter[] _performanceCounter = [];
        PerformanceCounter _bandwidth;
        Brush[] _heat = [];
        Brush _track;
        Color _fill;
    }
}
