using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace WuliuMonitor
{
    public sealed class MappingDialog : Form
    {
        private readonly TextBox offsetXBox;
        private readonly TextBox offsetYBox;
        private readonly TextBox rotationBox;
        private readonly TextBox scaleBox;
        private readonly TextBox yawOffsetBox;
        private readonly Label validationLabel;
        private readonly MappingSettings initial;

        public MappingSettings ResultSettings { get; private set; }

        public MappingDialog(MappingSettings current)
        {
            initial = current != null ? current.Clone() : MappingSettings.CreateInferredDefault();
            Text = "坐标映射设置";
            ClientSize = new Size(480, 568);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Base;

            Label title = new Label();
            title.Text = "OPS → 场地坐标映射";
            title.Font = Theme.Title;
            title.ForeColor = Theme.Text;
            title.AutoSize = false;
            title.Location = new Point(28, 22);
            title.Size = new Size(420, 34);
            Controls.Add(title);

            Label intro = new Label();
            intro.Text = "新坐标系：启停区2左下角为 (0,0)，X+ 向右，Y+ 向上；地图已顺时针旋转 90°。\r\nOPS 的 X/Y 两轴与场地平面相反，默认旋转 180° 后前后左右与车头方向一致。";
            intro.Font = Theme.Small;
            intro.ForeColor = Theme.Muted;
            intro.AutoSize = false;
            intro.Location = new Point(28, 62);
            intro.Size = new Size(424, 48);
            Controls.Add(intro);

            offsetXBox = AddRow("X 平移  (mm)", 126);
            offsetYBox = AddRow("Y 平移  (mm)", 174);
            rotationBox = AddRow("坐标系旋转  (°)", 222);
            scaleBox = AddRow("比例  (mm / 原始单位)", 270);
            yawOffsetBox = AddRow("航向偏置  (°)", 318);

            offsetXBox.Text = F(initial.OffsetXMm);
            offsetYBox.Text = F(initial.OffsetYMm);
            rotationBox.Text = F(initial.RotationDeg);
            scaleBox.Text = F(initial.ScaleMmPerUnit);
            yawOffsetBox.Text = F(initial.YawOffsetDeg);

            Label formula = new Label();
            formula.Text = "旋转与缩放作用于 OPS 平面坐标；航向单独叠加偏置。\r\n默认预设：X 平移 0 mm、Y 平移 0 mm、旋转 180°、比例 1000、航向偏置 +90°（0°朝上）。";
            formula.Font = Theme.Tiny;
            formula.ForeColor = Theme.Faint;
            formula.AutoSize = false;
            formula.Location = new Point(28, 368);
            formula.Size = new Size(424, 42);
            Controls.Add(formula);

            validationLabel = new Label();
            validationLabel.AutoSize = false;
            validationLabel.Location = new Point(28, 419);
            validationLabel.Size = new Size(424, 24);
            validationLabel.ForeColor = Theme.Red;
            validationLabel.Font = Theme.Small;
            Controls.Add(validationLabel);

            PillButton preset = new PillButton();
            preset.Text = "恢复推断预设";
            preset.Kind = ButtonKind.Secondary;
            preset.Location = new Point(28, 474);
            preset.Size = new Size(124, 38);
            preset.Click += delegate
            {
                MappingSettings defaults = MappingSettings.CreateInferredDefault();
                offsetXBox.Text = F(defaults.OffsetXMm);
                offsetYBox.Text = F(defaults.OffsetYMm);
                rotationBox.Text = F(defaults.RotationDeg);
                scaleBox.Text = F(defaults.ScaleMmPerUnit);
                yawOffsetBox.Text = F(defaults.YawOffsetDeg);
                validationLabel.Text = "";
            };
            Controls.Add(preset);

            PillButton cancel = new PillButton();
            cancel.Text = "取消";
            cancel.Kind = ButtonKind.Ghost;
            cancel.Location = new Point(270, 474);
            cancel.Size = new Size(80, 38);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            PillButton apply = new PillButton();
            apply.Text = "应用";
            apply.Kind = ButtonKind.Accent;
            apply.Location = new Point(360, 474);
            apply.Size = new Size(92, 38);
            apply.Click += ApplyClicked;
            Controls.Add(apply);

            AcceptButton = apply;
            CancelButton = cancel;
        }

        private TextBox AddRow(string labelText, int y)
        {
            Label label = new Label();
            label.Text = labelText;
            label.ForeColor = Theme.Muted;
            label.AutoSize = false;
            label.Location = new Point(28, y + 4);
            label.Size = new Size(220, 26);
            label.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(label);

            TextBox box = new TextBox();
            box.Location = new Point(260, y + 2);
            box.Size = new Size(192, 30);
            box.BackColor = Theme.Tile;
            box.ForeColor = Theme.Text;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Font = Theme.Number;
            box.TextAlign = HorizontalAlignment.Right;
            Controls.Add(box);
            return box;
        }

        private void ApplyClicked(object sender, EventArgs e)
        {
            double offsetX;
            double offsetY;
            double rotation;
            double scale;
            double yawOffset;
            if (!TryNumber(offsetXBox.Text, out offsetX) || !TryNumber(offsetYBox.Text, out offsetY) ||
                !TryNumber(rotationBox.Text, out rotation) || !TryNumber(scaleBox.Text, out scale) ||
                !TryNumber(yawOffsetBox.Text, out yawOffset))
            {
                validationLabel.Text = "请输入有限数字，小数点使用英文句点。";
                return;
            }
            if (scale <= 0.0001 || scale > 1000000.0)
            {
                validationLabel.Text = "比例必须大于 0 且不超过 1,000,000。";
                return;
            }
            if (Math.Abs(offsetX) > 1000000.0 || Math.Abs(offsetY) > 1000000.0 ||
                Math.Abs(rotation) > 36000.0 || Math.Abs(yawOffset) > 36000.0)
            {
                validationLabel.Text = "数值范围过大，请检查单位。";
                return;
            }
            MappingSettings result = new MappingSettings();
            result.OffsetXMm = offsetX;
            result.OffsetYMm = offsetY;
            result.RotationDeg = rotation;
            result.ScaleMmPerUnit = scale;
            result.YawOffsetDeg = yawOffset;
            ResultSettings = result;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static bool TryNumber(string text, out double value)
        {
            return double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static string F(double value)
        {
            return value.ToString("G12", CultureInfo.InvariantCulture);
        }
    }
}
