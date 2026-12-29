using System;
using System.Globalization;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): a time of day as HH:mm with up / down arrows, in place of the DateTimePicker (which can't be
    // shown dark). The value is the minute of the day.
    public sealed class TimeField : NumericUpDown
    {
        public TimeField()
        {
            Maximum = 24 * 60 - 1;
            Increment = 15;
        }

        public TimeSpan Time
        {
            get { return TimeSpan.FromMinutes((int)Value); }
            set { Value = Math.Max(Minimum, Math.Min(Maximum, (int)value.TotalMinutes)); UpdateEditText(); }
        }

        static string Format(decimal minutes)
        {
            int m = (int)minutes;
            return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        protected override void UpdateEditText()
        {
            Text = Format(Value);
        }

        protected override void ValidateEditText()
        {
            TimeSpan t;
            if (TimeSpan.TryParseExact((Text ?? "").Trim(), new[] { "h\\:mm", "hh\\:mm" }, CultureInfo.InvariantCulture, out t) && t.TotalMinutes >= 0 && t.TotalMinutes <= (double)Maximum)
                Value = (int)t.TotalMinutes;
            UserEdit = false;
            UpdateEditText();
        }
    }
}
