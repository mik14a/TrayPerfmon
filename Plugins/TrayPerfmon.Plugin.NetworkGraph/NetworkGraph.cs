using System;
using System.Collections.Generic;
using System.ComponentModel.Plugin;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.Humanize;

namespace TrayPerfmon.Plugin.NetworkGraph
{
    [Plugin("NetworkGraph", "Network send / receive rate")]
    public partial class NetworkGraph : NotifyIconPlugin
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
        const int Samples = FramesPerSecond * 2;
        // Auto-scale floor: idle traffic still draws a visible line, never divides by zero.
        const float ScaleFloor = 1024f; // 1 KiB/s

        public NetworkGraph()
            : base(1000 / FramesPerSecond) {
            _queue = new Queue<float>[2];
            for (var rw = 0; rw < 2; ++rw) {
                _queue[rw] = new Queue<float>();
                for (var i = 0; i < Samples; ++i) {
                    _queue[rw].Enqueue(0f);
                }
            }
        }

        protected override void ApplySettings() {
            var instance = InstanceName ?? GetInstances().FirstOrDefault() ?? "_Total";
            InstanceName = instance;
            foreach (var counter in _performanceCounter) {
                counter.Dispose();
            }
            _performanceCounter = [
                new PerformanceCounter("Network Interface", "Bytes Received/sec", instance, true),
                new PerformanceCounter("Network Interface", "Bytes Sent/sec", instance, true),
            ];
            foreach (var range in _range) {
                range.Value.Dispose();
            }
            var converter = new ColorConverter();
            _range = [
                new(0f, new Pen((Color)converter.ConvertFrom(Low))),
                new(1f, new Pen((Color)converter.ConvertFrom(Middle))),
                new(3f, new Pen((Color)converter.ConvertFrom(High)))
            ];
            _fill = (Color)converter.ConvertFrom(Fill);
        }

        protected override void Clear(Graphics graphics) {
            graphics.Clear(_fill);
        }

        protected override void Draw(Graphics graphics) {
            var value = _performanceCounter.Select(counter => counter.NextValue()).ToArray();
            for (var rw = 0; rw < 2; ++rw) {
                _queue[rw].Enqueue(value[rw]);
                while (Samples < _queue[rw].Count) {
                    _ = _queue[rw].Dequeue();
                }
            }
            _receive = value[0];
            _send = value[1];

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = graphics.VisibleClipBounds;
            var start = (int)bounds.X;
            var count = (int)bounds.Width;
            // Auto-scale to the busiest recent sample so bursts stay readable.
            var limit = Math.Max(ScaleFloor, _queue[0].Concat(_queue[1]).Max());
            var center = bounds.Height / 2f;
            for (var rw = 0; rw < 2; ++rw) {
                var average = _queue[rw].Average();
                var delta = rw == 0 ? -center : center;
                var draw = _queue[rw].Reverse().Take(count).Select(q => q / limit);
                var disp = draw.Select(q => float.IsNaN(q) ? 0f : Math.Min(1f, q));

                var pen = _range.Last(range => range.Key <= average).Value;
                var points = Enumerable.Range(start, count).Reverse().Zip(disp, (x, y) => new PointF(x, center + y * delta)).ToArray();
                graphics.DrawLines(pen, points);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                foreach (var counter in _performanceCounter) {
                    counter.Dispose();
                }
                foreach (var range in _range) {
                    range.Value.Dispose();
                }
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

        readonly Queue<float>[] _queue;

        float _receive;
        float _send; // Cached values for balloon tip text; updated in Draw().

        PerformanceCounter[] _performanceCounter = [];
        KeyValuePair<float, Pen>[] _range = [];
        Color _fill;
    }
}