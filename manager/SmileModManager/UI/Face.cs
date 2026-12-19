using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SmileModManager.UI
{
    public enum Mood { Happy, Asleep, Worried, Broken }

    /// <summary>La faccina di Smile: la bocca è un boomerang. Cambia espressione con lo stato.</summary>
    public sealed class Face : FrameworkElement
    {
        public static readonly DependencyProperty MoodProperty = DependencyProperty.Register(nameof(Mood), typeof(Mood), typeof(Face),
            new FrameworkPropertyMetadata(Mood.Happy, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Face),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

        public Mood Mood { get => (Mood)GetValue(MoodProperty); set => SetValue(MoodProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2;
            Draw(dc, new Point(ActualWidth / 2, ActualHeight / 2), r, Mood, Fill, (Brush)FindResource("Inchiostro"));
        }

        internal static void Draw(DrawingContext dc, Point c, double r, Mood mood, Brush fill, Brush ink)
        {
            dc.DrawEllipse(fill, null, c, r, r);
            Point P(double x, double y) => new Point(c.X + x * r, c.Y + y * r);
            var line = new Pen(ink, r * 0.17) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            if (mood == Mood.Asleep)
            {
                dc.DrawLine(line, P(-0.48, -0.18), P(-0.22, -0.18));
                dc.DrawLine(line, P(0.22, -0.18), P(0.48, -0.18));
                dc.DrawLine(line, P(-0.2, 0.34), P(0.2, 0.34));
                return;
            }
            if (mood == Mood.Broken)
                foreach (int s in new[] { -1, 1 })
                {
                    dc.DrawLine(line, P(s * 0.35 - 0.13, -0.35), P(s * 0.35 + 0.13, -0.09));
                    dc.DrawLine(line, P(s * 0.35 + 0.13, -0.35), P(s * 0.35 - 0.13, -0.09));
                }
            else
            {
                dc.DrawEllipse(ink, null, P(-0.34, -0.24), r * 0.13, r * 0.17);
                dc.DrawEllipse(ink, null, P(0.34, -0.24), r * 0.13, r * 0.17);
            }

            // Boomerang: due bracci e un gomito morbido. Capovolto quando qualcosa non va.
            double f = mood == Mood.Happy ? 1 : -1, y = mood == Mood.Happy ? 0.12 : 0.62;
            var g = new StreamGeometry();
            using (var k = g.Open())
            {
                k.BeginFigure(P(-0.6, y), true, true);
                k.QuadraticBezierTo(P(-0.42, y + f * 0.02), P(-0.3, y + f * 0.14), true, true);
                k.QuadraticBezierTo(P(0, y + f * 0.36), P(0.3, y + f * 0.14), true, true);
                k.QuadraticBezierTo(P(0.42, y + f * 0.02), P(0.6, y), true, true);
                k.QuadraticBezierTo(P(0.66, y + f * 0.12), P(0.56, y + f * 0.22), true, true);
                k.QuadraticBezierTo(P(0, y + f * 0.86), P(-0.56, y + f * 0.22), true, true);
                k.QuadraticBezierTo(P(-0.66, y + f * 0.12), P(-0.6, y), true, true);
            }
            dc.DrawGeometry(ink, null, g);
        }
    }

    /// <summary>Interruttore di una mod: accesa sorride, spenta dorme, se non può partire si preoccupa.</summary>
    public sealed class SmileSwitch : ToggleButton
    {
        public static readonly DependencyProperty MoodProperty = DependencyProperty.Register(nameof(Mood), typeof(Mood), typeof(SmileSwitch),
            new FrameworkPropertyMetadata(Mood.Happy, FrameworkPropertyMetadataOptions.AffectsRender));
        private static readonly DependencyProperty PositionProperty = DependencyProperty.Register("Position", typeof(double), typeof(SmileSwitch),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public Mood Mood { get => (Mood)GetValue(MoodProperty); set => SetValue(MoodProperty, value); }

        public SmileSwitch()
        {
            Width = 54;
            Height = 30;
            Template = null;
            Cursor = System.Windows.Input.Cursors.Hand;
            FocusVisualStyle = (Style)Application.Current.FindResource("Fuoco");
            Loaded += (_, __) => Slide(false);
            Checked += (_, __) => Slide(IsLoaded);
            Unchecked += (_, __) => Slide(IsLoaded);
        }

        /// <summary>Chiesto il cambio, con mouse, tastiera o lettore di schermo. Lo stato cambia solo quando la mod è cambiata davvero.</summary>
        public event EventHandler Switched;
        protected override void OnToggle() => Switched?.Invoke(this, EventArgs.Empty);

        private void Slide(bool animate)
        {
            double to = IsChecked == true ? 1 : 0;
            if (animate && SystemParameters.ClientAreaAnimation)
                BeginAnimation(PositionProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(130)) { EasingFunction = new QuadraticEase() });
            else { BeginAnimation(PositionProperty, null); SetValue(PositionProperty, to); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double h = ActualHeight, r = h / 2, p = (double)GetValue(PositionProperty);
            var track = (Brush)FindResource(IsChecked != true ? "Grigio" : Mood == Mood.Happy ? "Alga" : "Anguria");
            if (!IsEnabled) dc.PushOpacity(0.5);
            dc.DrawRoundedRectangle(track, null, new Rect(0, 0, ActualWidth, h), r, r);
            Face.Draw(dc, new Point(r + p * (ActualWidth - h), r), r - 3, Mood, p > 0.5 ? (Brush)FindResource("Giallo") : Brushes.White, (Brush)FindResource("Inchiostro"));
            if (!IsEnabled) dc.Pop();
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == IsEnabledProperty) InvalidateVisual();
        }
    }
}
