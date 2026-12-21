using System;
using System.Collections.Generic;
using System.ComponentModel.Plugin;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.Humanize;
using Microsoft.VisualBasic.Devices;

namespace TrayPerfmon.Plugin.MemoryMeter
{
    [Plugin("MemoryMeter", "Display memory usage")]
    public class MemoryMeter : NotifyIconPlugin
    {
        // Dark-editor palette (Dracula accents — higher contrast than One Dark).
        public string CommitLow { get; set; } = "#50fa7b";
        public string CommitMiddle { get; set; } = "#8be9fd";
        public string CommitHigh { get; set; } = "#fa50cf";
        public string UseLow { get; set; } = "#ffb86c";
        public string UseMiddle { get; set; } = "#f1fa8c";
        public string UseHigh { get; set; } = "#6cb3ff";
        public string Fill { get; set; } = "#08000000";

        protected override string BalloonTipText {
            get {
                var committed = (Committed * 100).ToString("0.00");
                var use = (Use * 100).ToString("0.00");
                var available = ((long)_available).ToString(Multiple.Binary);
                var max = ((long)_max).ToString(Multiple.Binary);
                return $"{committed}% Committed / {use}% Use ({available} / {max})";
            }
        }
        protected float Committed { get; private set; }
        protected float Use { get; private set; }

        const int FramesPerSecond = 15;

        public MemoryMeter()
            : base(1000 / FramesPerSecond) {
            _max = new ComputerInfo().TotalPhysicalMemory;
        }

        protected override void ApplySettings() {
            const string categoryName = "Memory";
            foreach (var counter in _performanceCounter) {
                counter.Dispose();
            }
            _performanceCounter = [
                new PerformanceCounter(categoryName, "% Committed Bytes In Use", true),
                new PerformanceCounter(categoryName, "Available Bytes", true)
            ];
            foreach (var series in _range) {
                foreach (var range in series) {
                    range.Value.Dispose();
                }
            }
            _fill?.Dispose();
            var converter = new ColorConverter();
            _range = [
                [
                    new(0.5f, new SolidBrush((Color)converter.ConvertFrom(CommitLow))),
                    new(0.75f, new SolidBrush((Color)converter.ConvertFrom(CommitMiddle))),
                    new(1f, new SolidBrush((Color)converter.ConvertFrom(CommitHigh)))
                ],
                [
                    new(0.5f, new SolidBrush((Color)converter.ConvertFrom(UseLow))),
                    new(0.75f, new SolidBrush((Color)converter.ConvertFrom(UseMiddle))),
                    new(1f, new SolidBrush((Color)converter.ConvertFrom(UseHigh)))
                ]
            ];
            _fill = new SolidBrush((Color)converter.ConvertFrom(Fill));
        }

        protected override void Clear(Graphics graphics) {
            // Corners stay fully transparent; discs paint their own (semi-transparent) body.
            graphics.Clear(Color.Transparent);
        }

        protected override void Draw(Graphics graphics) {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.CompositingMode = CompositingMode.SourceCopy;

            var value = _performanceCounter.Select(counter => counter.NextValue()).ToArray();
            _available = (ulong)value[1];  // Available Bytes
            Committed = Math.Clamp(value[0] / 100f, 0f, 1f);
            Use = Math.Clamp(1f - (float)_available / _max, 0f, 1f);
            var size = IconSize;
            var bounds = new RectangleF(0, 0, size - 1, size - 1);
            DrawMeter(graphics, Committed, bounds, 0);
            DrawMeter(graphics, Use, RectangleF.Inflate(bounds, -bounds.Width / 5, -bounds.Height / 5), 1);

            void DrawMeter(Graphics g, float v, RectangleF r, int series) {
                g.FillEllipse(_fill, r); // Unused arc: semi-transparent disc (circle-only icon is fine; no square plate).
                var brush = _range[series].First(range => v <= range.Key).Value;
                g.FillPie(brush, r.X, r.Y, r.Width, r.Height, 90f, 360f * v);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                foreach (var counter in _performanceCounter) {
                    counter.Dispose();
                }
                foreach (var series in _range) {
                    foreach (var range in series) {
                        range.Value.Dispose();
                    }
                }
                _fill?.Dispose();
            }
            base.Dispose(disposing);
        }

        readonly ulong _max;
        ulong _available; // Cached value for balloon tip text; updated in Draw().

        PerformanceCounter[] _performanceCounter = [];
        KeyValuePair<float, Brush>[][] _range = [];
        Brush _fill;
    }
}
