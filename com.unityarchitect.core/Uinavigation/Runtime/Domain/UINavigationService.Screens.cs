using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public sealed partial class UINavigationService
    {
        private async Task PushScreenCoreAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken)
        {
            Entry current;
            int order;

            lock (_stateGate)
            {
                EnsureRouteNotPresentLocked(
                    _screens,
                    request.Route,
                    "screen");
                current = GetLastLocked(_screens);
                order = _screens.Count;
            }

            Entry next = await AcquireEntryAsync(
                request.Route,
                UINavigationLayer.Screen,
                request,
                order,
                cancellationToken);
            bool committed = false;

            try
            {
                UINavigationContext enterContext = next.CreateContext(
                    UINavigationOperation.Push);

                await next.Target.PrepareAsync(
                    enterContext,
                    cancellationToken);
                next.EnterScope();

                bool currentPaused = false;
                bool nextEnterAttempted = false;

                try
                {
                    await current.Target.PauseAsync(
                        current.CreateContext(UINavigationOperation.Pause),
                        cancellationToken);
                    currentPaused = true;

                    nextEnterAttempted = true;
                    await next.Target.EnterAsync(
                        enterContext,
                        cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (Exception exception)
                {
                    throw await RollbackPushAsync(
                        exception,
                        current,
                        next,
                        currentPaused,
                        nextEnterAttempted);
                }

                lock (_stateGate)
                {
                    ThrowIfOperationDisposedLocked();
                    _screens.Add(next);
                    committed = true;
                }
            }
            finally
            {
                if (!committed)
                {
                    ReleaseEntry(next);
                }
            }

            NotifyChanged();
        }

        private async Task ReplaceScreenCoreAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken)
        {
            Entry current;
            int currentIndex;

            lock (_stateGate)
            {
                currentIndex = _screens.Count - 1;
                current = _screens[currentIndex];

                if (!string.Equals(
                        current.Request.Route,
                        request.Route,
                        StringComparison.Ordinal))
                {
                    EnsureRouteNotPresentLocked(
                        _screens,
                        request.Route,
                        "screen");
                }
            }

            Entry next = await AcquireEntryAsync(
                request.Route,
                UINavigationLayer.Screen,
                request,
                current.Order,
                cancellationToken);
            bool committed = false;

            try
            {
                UINavigationContext enterContext = next.CreateContext(
                    UINavigationOperation.Replace);

                await next.Target.PrepareAsync(
                    enterContext,
                    cancellationToken);
                next.EnterScope();

                bool currentExitAttempted = false;
                bool nextEnterAttempted = false;

                try
                {
                    currentExitAttempted = true;
                    await current.Target.ExitAsync(
                        current.CreateContext(UINavigationOperation.Replace),
                        cancellationToken);

                    nextEnterAttempted = true;
                    await next.Target.EnterAsync(
                        enterContext,
                        cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (Exception exception)
                {
                    throw await RollbackReplaceAsync(
                        exception,
                        current,
                        next,
                        currentExitAttempted,
                        nextEnterAttempted);
                }

                lock (_stateGate)
                {
                    ThrowIfOperationDisposedLocked();
                    _screens[currentIndex] = next;
                    committed = true;
                }
            }
            finally
            {
                if (!committed)
                {
                    ReleaseEntry(next);
                }
            }

            ReleaseEntry(current);
            NotifyChanged();
        }

        private async Task<bool> PopScreenCoreAsync(
            CancellationToken cancellationToken)
        {
            Entry current;
            Entry previous;

            lock (_stateGate)
            {
                if (_screens.Count <= 1)
                {
                    return false;
                }

                current = _screens[_screens.Count - 1];
                previous = _screens[_screens.Count - 2];
            }

            bool currentExitAttempted = false;
            bool previousResumeAttempted = false;

            try
            {
                currentExitAttempted = true;
                await current.Target.ExitAsync(
                    current.CreateContext(UINavigationOperation.Pop),
                    cancellationToken);

                previousResumeAttempted = true;
                await previous.Target.ResumeAsync(
                    previous.CreateContext(UINavigationOperation.Resume),
                    cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception exception)
            {
                throw await RollbackPopAsync(
                    exception,
                    current,
                    previous,
                    currentExitAttempted,
                    previousResumeAttempted);
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                _screens.RemoveAt(_screens.Count - 1);
            }

            ReleaseEntry(current);
            NotifyChanged();
            return true;
        }

        private async Task<bool> BackCoreAsync(
            CancellationToken cancellationToken)
        {
            bool hasPopup;

            lock (_stateGate)
            {
                hasPopup = _popups.Count > 0;
            }

            return hasPopup
                ? await DismissPopupCoreAsync(true, cancellationToken)
                : await PopScreenCoreAsync(cancellationToken);
        }

        private async Task<Exception> RollbackPushAsync(
            Exception primaryException,
            Entry current,
            Entry next,
            bool currentPaused,
            bool nextEnterAttempted)
        {
            List<Exception> cleanupExceptions =
                new List<Exception>();

            if (nextEnterAttempted)
            {
                await TryCleanupAsync(
                    () => next.Target.ExitAsync(
                        next.CreateContext(UINavigationOperation.Dismiss),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            if (currentPaused && current != null)
            {
                await TryCleanupAsync(
                    () => current.Target.ResumeAsync(
                        current.CreateContext(UINavigationOperation.Resume),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            return Combine(
                "Navigation push failed and rollback also failed.",
                primaryException,
                cleanupExceptions);
        }

        private async Task<Exception> RollbackReplaceAsync(
            Exception primaryException,
            Entry current,
            Entry next,
            bool currentExitAttempted,
            bool nextEnterAttempted)
        {
            List<Exception> cleanupExceptions =
                new List<Exception>();

            if (nextEnterAttempted)
            {
                await TryCleanupAsync(
                    () => next.Target.ExitAsync(
                        next.CreateContext(UINavigationOperation.Dismiss),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            if (currentExitAttempted && current != null)
            {
                await TryCleanupAsync(
                    () => current.Target.EnterAsync(
                        current.CreateContext(UINavigationOperation.Resume),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            return Combine(
                "Navigation replacement failed and rollback also failed.",
                primaryException,
                cleanupExceptions);
        }

        private async Task<Exception> RollbackPopAsync(
            Exception primaryException,
            Entry current,
            Entry previous,
            bool currentExitAttempted,
            bool previousResumeAttempted)
        {
            List<Exception> cleanupExceptions =
                new List<Exception>();

            if (previousResumeAttempted && previous != null)
            {
                await TryCleanupAsync(
                    () => previous.Target.PauseAsync(
                        previous.CreateContext(UINavigationOperation.Pause),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            if (currentExitAttempted && current != null)
            {
                await TryCleanupAsync(
                    () => current.Target.EnterAsync(
                        current.CreateContext(UINavigationOperation.Resume),
                        CancellationToken.None),
                    cleanupExceptions);
            }

            return Combine(
                "Navigation pop failed and rollback also failed.",
                primaryException,
                cleanupExceptions);
        }
    }
}
