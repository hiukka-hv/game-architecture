using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    public sealed partial class UnityRuntimeDebugHost
    {
        private static Color SeverityColor(DebugSeverity severity)
        {
            return severity == DebugSeverity.Error ? new Color(1f, 0.4f, 0.38f) :
                severity == DebugSeverity.Warning ? new Color(1f, 0.82f, 0.3f) : Color.white;
        }

        private bool ControlMatches(DebugControl control)
        {
            try
            {
                if (control.VisibleWhen != null && !control.VisibleWhen())
                {
                    return false;
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(control, control.Label, exception);
                return false;
            }
            string query = _search?.Trim();
            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            if (control.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return control is DebugValue value &&
                   GetCachedValue(value).IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private string GetCachedValue(DebugValue value)
        {
            if (_valueCache.TryGetValue(value, out string cached))
            {
                return cached;
            }

            string current;

            try
            {
                current = SafeValue(value.GetValue());
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(value, value.Label, exception);
                current =
                    $"ERROR · {exception.GetType().Name}: {exception.Message}";
            }

            _valueCache.Add(value, current);
            return current;
        }

        private string GetCachedText(DebugTextArea area)
        {
            if (!_textCache.TryGetValue(area, out string text))
            {
                try
                {
                    text = area.Read() ?? string.Empty;
                }
                catch (ExitGUIException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    ReportControlFailure(area, area.Label, exception);
                    text = "ERROR: " + exception.Message;
                }
                _textCache.Add(area, text);
            }
            return text;
        }

        private static string SafeValue(string value)
        {
            return string.IsNullOrEmpty(value) ? "—" : value;
        }

        private void RefreshValueCacheIfNeeded()
        {
            if (Time.unscaledTime < _nextValueRefresh)
            {
                return;
            }

            _valueCache.Clear();
            _textCache.Clear();
            _nextValueRefresh =
                Time.unscaledTime + _config.RefreshInterval;
        }

        private void CopySelectedPageSnapshot()
        {
            if (_pageRegistry.Count == 0)
            {
                _status = "No debug page to copy";
                return;
            }

            DebugPage page = _pageRegistry.GetOrCreatePage(_navigation.SelectedPage);
            StringBuilder builder = new StringBuilder(1024);
            builder.AppendLine($"[{page.DisplayName}]");

            for (int index = 0; index < page.Controls.Count; index++)
            {
                DebugControl control = page.Controls[index];

                try
                {
                    if (control is DebugHeader header)
                    {
                        builder.AppendLine();
                        builder.AppendLine(header.Label);
                    }
                    else if (control is DebugValue value)
                    {
                        builder.AppendLine($"{value.Label}: {GetCachedValue(value)}");
                    }
                    else if (control is DebugToggle toggle)
                    {
                        builder.AppendLine($"{toggle.Label}: {toggle.GetValue()}");
                    }
                    else if (control is DebugSlider slider)
                    {
                        builder.AppendLine($"{slider.Label}: {slider.GetValue():0.###}");
                    }
                    else if (control is DebugTextField textField)
                    {
                        builder.AppendLine($"{textField.Label}: {textField.GetValue()}");
                    }
                }
                catch (ExitGUIException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    ReportControlFailure(control, control.Label, exception);
                    builder.AppendLine($"{control.Label}: <error: {exception.Message}>");
                }
            }

            GUIUtility.systemCopyBuffer = builder.ToString();
            if (!_operationFailed)
            {
                _status = $"Copied {page.DisplayName} snapshot";
            }
        }
    }
}
