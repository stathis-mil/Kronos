using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Kronos.Views.Controls
{
    /// <summary>
    /// Semi-transparent overlay με spinner για async λειτουργίες.
    /// Χρήση:
    /// <code>
    ///   &lt;controls:LoadingOverlay
    ///       Visibility="{Binding IsBusy, Converter={StaticResource BooleanToVisibilityConverter}}"
    ///       Message="Φόρτωση..." /&gt;
    /// </code>
    /// </summary>
    public partial class LoadingOverlay : UserControl
    {
        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string), typeof(LoadingOverlay),
                new PropertyMetadata("Παρακαλώ περιμένετε..."));

        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public LoadingOverlay()
        {
            InitializeComponent();
            IsVisibleChanged += OnVisibleChanged;
        }

        private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if ((bool)e.NewValue)
            {
                if (Resources["SpinStoryboard"] is Storyboard sb)
                {
                    sb.Begin(this, true);
                }
            }
            else
            {
                if (Resources["SpinStoryboard"] is Storyboard sb)
                {
                    sb.Stop(this);
                }
            }
        }
    }
}
