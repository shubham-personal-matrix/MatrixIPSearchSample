using System.Windows;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors;

namespace MatrixIPSearchTool.Behaviors
{
    public class WindowDragBehavior : Behavior<Window>
    {
        public double TitleBarHeight { get; set; } = 32;

        protected override void OnAttached()
            => AssociatedObject.MouseDown += OnMouseDown;

        protected override void OnDetaching()
            => AssociatedObject.MouseDown -= OnMouseDown;

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left &&
                e.GetPosition(AssociatedObject).Y <= TitleBarHeight)
            {
                AssociatedObject.DragMove();
            }
        }
    }

    public class PasswordBoxBindingBehavior : Behavior<System.Windows.Controls.PasswordBox>
    {
        public static readonly DependencyProperty PasswordProperty =
            DependencyProperty.Register(nameof(Password), typeof(string),
                typeof(PasswordBoxBindingBehavior),
                new FrameworkPropertyMetadata(string.Empty,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnPasswordChanged));

        public string Password
        {
            get => (string)GetValue(PasswordProperty);
            set => SetValue(PasswordProperty, value);
        }

        private bool _updatingFromCode;

        protected override void OnAttached()
            => AssociatedObject.PasswordChanged += OnPasswordBoxChanged;

        protected override void OnDetaching()
            => AssociatedObject.PasswordChanged -= OnPasswordBoxChanged;

        private void OnPasswordBoxChanged(object sender, RoutedEventArgs e)
        {
            _updatingFromCode = true;
            Password = AssociatedObject.Password;
            _updatingFromCode = false;
        }

        private static void OnPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var b = (PasswordBoxBindingBehavior)d;
            if (!b._updatingFromCode && b.AssociatedObject != null)
                b.AssociatedObject.Password = (string)e.NewValue ?? string.Empty;
        }
    }
}
