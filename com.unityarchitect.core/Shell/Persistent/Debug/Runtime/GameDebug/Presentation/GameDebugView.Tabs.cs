using System;
using System.Collections.Generic;
using TMPro;
using UnityArchitect.Core.Diagnostics;
using UnityEngine;
using UnityEngine.UI;

namespace Game.GameDebug
{
    // The tab row over the rows: one tab per section, a tap shows that section only. The row scrolls sideways when the
    // tabs do not fit. A popup prefab without a tab row keeps the list of titles that open and fold.
    public sealed partial class GameDebugView
    {
        // The section the tester opened last, kept for the session so the popup reopens on it.
        private static string _lastTab;

        private readonly List<(string Section, Graphic Background)> _tabs = new List<(string, Graphic)>();
        private string _tab;

        private bool HasTabs => tabContent != null && tabTemplate != null;

        private void AddTabs(IReadOnlyList<DebugPage> pages)
        {
            // A section can be missing in this scene, such as the level's in the menu; its tab stays remembered.
            _tab = pages.Count > 0 ? pages[0].Id : null;
            foreach (DebugPage page in pages)
            {
                string section = page.Id;
                if (string.Equals(section, _lastTab, StringComparison.Ordinal))
                {
                    _tab = section;
                }

                GameObject tab = Instantiate(tabTemplate, tabContent);
                tab.name = tabTemplate.name;
                tab.SetActive(true);
                tab.GetComponentInChildren<TMP_Text>(true).text = page.DisplayName;
                AddTap(tab, () => OpenTab(section));
                _tabs.Add((section, tab.GetComponent<Graphic>()));
            }

            ShowOpenTab();
        }

        private void OpenTab(string section)
        {
            _tab = _lastTab = section;
            _openChoice = null;
            _filter = string.Empty;
            // Every section starts at its top, wherever the last one was scrolled to.
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);
            ShowOpenTab();
            RefreshValues();
        }

        private void ShowOpenTab()
        {
            foreach ((string section, Graphic background) in _tabs)
            {
                background.color = IsSectionOpen(section) ? selectedTabColor : tabColor;
            }
        }
    }
}
