using System;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    internal sealed class RuntimeDebugNavigationState
    {
        public int SelectedPage { get; private set; }
        public bool IsPickerOpen { get; private set; }

        public bool TogglePicker(int pageCount)
        {
            ClampToPageCount(pageCount);

            if (pageCount == 0)
            {
                IsPickerOpen = false;
                return false;
            }

            IsPickerOpen = !IsPickerOpen;
            return IsPickerOpen;
        }

        public bool DismissPicker()
        {
            if (!IsPickerOpen)
            {
                return false;
            }

            IsPickerOpen = false;
            return true;
        }

        public bool SelectPage(
            int pageIndex,
            int pageCount)
        {
            ValidatePageCount(pageCount);

            if (pageIndex < 0 || pageIndex >= pageCount)
            {
                throw new ArgumentOutOfRangeException(nameof(pageIndex));
            }

            bool changed = SelectedPage != pageIndex;
            SelectedPage = pageIndex;
            IsPickerOpen = false;
            return changed;
        }

        public bool MoveSelection(
            int offset,
            int pageCount)
        {
            ClampToPageCount(pageCount);

            if (pageCount <= 1 || offset == 0)
            {
                IsPickerOpen = false;
                return false;
            }

            int normalizedOffset = offset % pageCount;
            int next = (SelectedPage + normalizedOffset) % pageCount;
            if (next < 0)
            {
                next += pageCount;
            }

            bool changed = next != SelectedPage;
            SelectedPage = next;
            IsPickerOpen = false;
            return changed;
        }

        public bool ClampToPageCount(int pageCount)
        {
            ValidatePageCount(pageCount);

            int next = pageCount == 0
                ? 0
                : Math.Min(SelectedPage, pageCount - 1);
            bool changed = next != SelectedPage;
            SelectedPage = next;

            if (pageCount == 0)
            {
                IsPickerOpen = false;
            }

            return changed;
        }

        private static void ValidatePageCount(int pageCount)
        {
            if (pageCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageCount));
            }
        }
    }
}
