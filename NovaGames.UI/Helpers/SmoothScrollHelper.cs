using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NovaGames.UI.Helpers
{
    // Глобальний інерційний плавний скрол (як у сучасних браузерах) із VSync-інтерполяцією для всіх ScrollViewer
    public static class SmoothScrollHelper
    {
        private const double PixelsPerWheelNotch = 115.0;
        private const double SmoothingSpeed = 15.0;
        private const double StopThreshold = 0.4;

        private static bool _isRegistered;
        private static readonly ConditionalWeakTable<ScrollViewer, SmoothScrollState> States = new();

        public static void RegisterGlobally()
        {
            if (_isRegistered) return;
            _isRegistered = true;

            EventManager.RegisterClassHandler(
                typeof(ScrollViewer),
                UIElement.PreviewMouseWheelEvent,
                new MouseWheelEventHandler(OnScrollViewerPreviewMouseWheel),
                handledEventsToo: false);
        }

        private static void OnScrollViewerPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || sender is not ScrollViewer sv) return;

            // Ігноруємо внутрішні ScrollViewer у TextBox та неактивні контейнери
            if (sv.Name == "PART_ContentHost" || sv.ScrollableHeight <= 0) return;

            // Ігноруємо ComboBox-дропдауни та DataGrid із рядковим (не піксельним) скролом
            if (IsInsideComboBoxOrRowBasedGrid(sv)) return;

            // Якщо скролити далі в цьому напрямку вже нікуди — пропускаємо подію зовнішньому ScrollViewer
            if (e.Delta > 0 && sv.VerticalOffset <= 0.1) return;
            if (e.Delta < 0 && sv.VerticalOffset >= sv.ScrollableHeight - 0.1) return;

            var state = States.GetOrCreateValue(sv);

            // Якщо користувач перетягнув повзунок вручну — синхронізуємо ціль із поточною позицією
            if (!state.IsAnimating || Math.Abs(sv.VerticalOffset - state.LastAppliedOffset) > 2.0)
            {
                state.CurrentOffset = sv.VerticalOffset;
                state.TargetOffset = sv.VerticalOffset;
            }

            double deltaPixels = -(e.Delta / 120.0) * PixelsPerWheelNotch;
            state.TargetOffset = Math.Clamp(state.TargetOffset + deltaPixels, 0.0, sv.ScrollableHeight);

            StartAnimation(sv, state);
            e.Handled = true;
        }

        private static bool IsInsideComboBoxOrRowBasedGrid(ScrollViewer sv)
        {
            // Якщо CanContentScroll == true і це НЕ піксельний VirtualizingPanel (напр. DataGrid) — лишаємо нативний скрол
            if (sv.CanContentScroll)
            {
                var scrollUnit = VirtualizingPanel.GetScrollUnit(sv);
                if (sv.TemplatedParent is DependencyObject tp)
                {
                    if (tp is DataGrid) return true;
                    scrollUnit = VirtualizingPanel.GetScrollUnit(tp);
                }
                if (scrollUnit != ScrollUnit.Pixel) return true;
            }

            DependencyObject? parent = sv;
            while (parent != null)
            {
                if (parent is ComboBox or DataGrid)
                    return true;

                parent = VisualTreeHelper.GetParent(parent) ?? LogicalTreeHelper.GetParent(parent);
            }

            return false;
        }

        private static void StartAnimation(ScrollViewer sv, SmoothScrollState state)
        {
            if (state.IsAnimating) return;

            state.IsAnimating = true;
            state.LastTickMs = Stopwatch.GetTimestamp();

            state.RenderHandler = (_, _) =>
            {
                if (!sv.IsLoaded || !sv.IsVisible)
                {
                    StopAnimation(sv, state);
                    return;
                }

                // Перевіряємо, чи не перехопив користувач скролбар вручну
                if (Math.Abs(sv.VerticalOffset - state.LastAppliedOffset) > 2.5 && state.HasAppliedOnce)
                {
                    StopAnimation(sv, state);
                    return;
                }

                long now = Stopwatch.GetTimestamp();
                double dt = (now - state.LastTickMs) / (double)Stopwatch.Frequency;
                state.LastTickMs = now;
                dt = Math.Clamp(dt, 0.001, 0.05);

                state.TargetOffset = Math.Clamp(state.TargetOffset, 0.0, sv.ScrollableHeight);
                double diff = state.TargetOffset - state.CurrentOffset;

                if (Math.Abs(diff) <= StopThreshold)
                {
                    state.CurrentOffset = state.TargetOffset;
                    state.LastAppliedOffset = state.CurrentOffset;
                    state.HasAppliedOnce = true;
                    sv.ScrollToVerticalOffset(state.CurrentOffset);
                    StopAnimation(sv, state);
                    return;
                }

                // Експоненційне згладжування, незалежне від герцовки монітора (60/120/144 Гц)
                double factor = 1.0 - Math.Exp(-SmoothingSpeed * dt);
                state.CurrentOffset += diff * factor;
                state.LastAppliedOffset = state.CurrentOffset;
                state.HasAppliedOnce = true;
                sv.ScrollToVerticalOffset(state.CurrentOffset);
            };

            state.UnloadedHandler = (_, _) => StopAnimation(sv, state);
            sv.Unloaded += state.UnloadedHandler;
            CompositionTarget.Rendering += state.RenderHandler;
        }

        private static void StopAnimation(ScrollViewer sv, SmoothScrollState state)
        {
            if (!state.IsAnimating) return;
            state.IsAnimating = false;
            state.HasAppliedOnce = false;

            if (state.RenderHandler != null)
            {
                CompositionTarget.Rendering -= state.RenderHandler;
                state.RenderHandler = null;
            }

            if (state.UnloadedHandler != null)
            {
                sv.Unloaded -= state.UnloadedHandler;
                state.UnloadedHandler = null;
            }
        }

        private sealed class SmoothScrollState
        {
            public double CurrentOffset;
            public double TargetOffset;
            public double LastAppliedOffset;
            public long LastTickMs;
            public bool IsAnimating;
            public bool HasAppliedOnce;
            public EventHandler? RenderHandler;
            public RoutedEventHandler? UnloadedHandler;
        }
    }
}
