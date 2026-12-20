using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TrayPerfmon.Plugin.NetworkGraph
{
    public partial class NetworkGraph
    {
        protected override void ShowSettings() {
            string[] instances;
            try {
                instances = new PerformanceCounterCategory("Network Interface").GetInstanceNames();
            } catch {
                instances = [];
            }

            using var dialog = new Form {
                Text = "NetworkGraph - Select Interface",
                ClientSize = new Size(320, 130),
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false
            };

            var label = new Label {
                Text = "Network interface to monitor (Receive + Send):",
                Left = 10, Top = 10, Width = 300, Height = 30
            };

            var comboBox = new ComboBox {
                Left = 10,
                Top = 45,
                Width = 300,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            comboBox.Items.AddRange(instances);

            var idx = Array.IndexOf(instances, InstanceName);
            comboBox.SelectedIndex = idx >= 0 ? idx : 0;

            var okButton = new Button { Text = "OK", Left = 160, Top = 85, Width = 70, DialogResult = DialogResult.OK };
            var cancelButton = new Button { Text = "Cancel", Left = 240, Top = 85, Width = 70, DialogResult = DialogResult.Cancel };

            dialog.Controls.AddRange([label, comboBox, okButton, cancelButton]);
            dialog.AcceptButton = okButton;
            dialog.CancelButton = cancelButton;

            if (dialog.ShowDialog() == DialogResult.OK && comboBox.SelectedItem is string selected) {
                if (selected != InstanceName) {
                    InstanceName = selected;
                    Apply();
                }
            }
        }
    }
}