using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public sealed partial class UINavigationService
    {
        private async Task PresentPopupCoreAsync(
            UINavigationRequest request,
            UIPopupPresentationMode mode,
            CancellationToken cancellationToken)
        {
            Entry[] currentEntries;

            lock (_stateGate)
            {
                currentEntries = _popups.ToArray();

                if (mode != UIPopupPresentationMode.ReplaceCurrent &&
                    mode != UIPopupPresentationMode.DismissAll)
                {
                    EnsureRouteNotPresentLocked(
                        _popups,
                        request.Route,
                        "popup");
                }
            }

            int order = mode == UIPopupPresentationMode.ReplaceCurrent &&
                        currentEntries.Length > 0
                ? currentEntries[currentEntries.Length - 1].Order
                : mode == UIPopupPresentationMode.DismissAll
                    ? 0
                    : currentEntries.Length;
            Entry next = await AcquireEntryAsync(
                request.Route,
                UINavigationLayer.Popup,
                request,
                order,
                cancellationToken);
            bool committed = false;

            try
            {
                UINavigationContext context = next.CreateContext(
                    UINavigationOperation.Present);

                await next.Target.PrepareAsync(
                    context,
                    cancellationToken);
                next.EnterScope();

                switch (mode)
                {
                    case UIPopupPresentationMode.Stack:
                    case UIPopupPresentationMode.Enqueue:
                        await PresentStackedPopupAsync(
                            currentEntries,
                            next,
                            cancellationToken);
                        break;

                    case UIPopupPresentationMode.ReplaceCurrent:
                        await ReplaceCurrentPopupAsync(
                            currentEntries,
                            next,
                            cancellationToken);
                        break;

                    case UIPopupPresentationMode.DismissAll:
                        await ReplaceAllPopupsAsync(
                            currentEntries,
                            next,
                            cancellationToken);
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(
                            nameof(mode),
                            mode,
                            null);
                }

                committed = true;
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

        private async Task PresentStackedPopupAsync(
            Entry[] currentEntries,
            Entry next,
            CancellationToken cancellationToken)
        {
            Entry current = currentEntries.Length > 0
                ? currentEntries[currentEntries.Length - 1]
                : null;
            bool currentPaused = false;
            bool nextEnterAttempted = false;

            try
            {
                if (current != null)
                {
                    await current.Target.PauseAsync(
                        current.CreateContext(UINavigationOperation.Pause),
                        cancellationToken);
                    currentPaused = true;
                }

                nextEnterAttempted = true;
                await next.Target.EnterAsync(
                    next.CreateContext(UINavigationOperation.Present),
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
                _popups.Add(next);
            }
        }

        private async Task ReplaceCurrentPopupAsync(
            Entry[] currentEntries,
            Entry next,
            CancellationToken cancellationToken)
        {
            if (currentEntries.Length == 0)
            {
                await PresentStackedPopupAsync(
                    currentEntries,
                    next,
                    cancellationToken);
                return;
            }

            Entry current = currentEntries[currentEntries.Length - 1];
            bool currentExitAttempted = false;
            bool nextEnterAttempted = false;

            try
            {
                currentExitAttempted = true;
                await current.Target.ExitAsync(
                    current.CreateContext(UINavigationOperation.Dismiss),
                    cancellationToken);

                nextEnterAttempted = true;
                await next.Target.EnterAsync(
                    next.CreateContext(UINavigationOperation.Present),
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
                _popups[_popups.Count - 1] = next;
            }

            ReleaseEntry(current);
        }

        private async Task ReplaceAllPopupsAsync(
            Entry[] currentEntries,
            Entry next,
            CancellationToken cancellationToken)
        {
            int exitedCount = 0;
            bool nextEnterAttempted = false;

            try
            {
                for (int index = currentEntries.Length - 1;
                     index >= 0;
                     index--)
                {
                    await currentEntries[index].Target.ExitAsync(
                        currentEntries[index].CreateContext(
                            UINavigationOperation.Dismiss),
                        cancellationToken);
                    exitedCount++;
                }

                nextEnterAttempted = true;
                await next.Target.EnterAsync(
                    next.CreateContext(UINavigationOperation.Present),
                    cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception exception)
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

                await RestorePopupStackAsync(
                    currentEntries,
                    exitedCount,
                    cleanupExceptions);

                throw Combine(
                    "Popup replacement failed and rollback also failed.",
                    exception,
                    cleanupExceptions);
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                _popups.Clear();
                _popups.Add(next);
            }

            DisposeEntries(currentEntries);
        }

        private async Task<bool> DismissPopupCoreAsync(
            bool processQueue,
            CancellationToken cancellationToken,
            string requiredRoute = null)
        {
            Entry current;
            Entry previous;

            lock (_stateGate)
            {
                if (_popups.Count == 0)
                {
                    return false;
                }

                current = _popups[_popups.Count - 1];

                if (requiredRoute != null &&
                    !string.Equals(current.Request.Route, requiredRoute, StringComparison.Ordinal))
                {
                    return false;
                }

                previous = _popups.Count > 1
                    ? _popups[_popups.Count - 2]
                    : null;
            }

            bool currentExitAttempted = false;
            bool previousResumeAttempted = false;

            try
            {
                currentExitAttempted = true;
                await current.Target.ExitAsync(
                    current.CreateContext(UINavigationOperation.Dismiss),
                    cancellationToken);

                if (previous != null)
                {
                    previousResumeAttempted = true;
                    await previous.Target.ResumeAsync(
                        previous.CreateContext(UINavigationOperation.Resume),
                        cancellationToken);
                }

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

            bool becameEmpty;

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                _popups.RemoveAt(_popups.Count - 1);
                becameEmpty = _popups.Count == 0;
            }

            ReleaseEntry(current);
            NotifyChanged();

            if (processQueue && becameEmpty)
            {
                await TryPresentNextQueuedPopupAsync();
            }

            return true;
        }

        private async Task DismissAllPopupsCoreAsync(
            bool clearQueue,
            bool processQueue,
            CancellationToken cancellationToken)
        {
            Entry[] currentEntries;

            lock (_stateGate)
            {
                currentEntries = _popups.ToArray();
            }

            int exitedCount = 0;

            try
            {
                for (int index = currentEntries.Length - 1;
                     index >= 0;
                     index--)
                {
                    await currentEntries[index].Target.ExitAsync(
                        currentEntries[index].CreateContext(
                            UINavigationOperation.Dismiss),
                        cancellationToken);
                    exitedCount++;
                }

                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception exception)
            {
                List<Exception> cleanupExceptions =
                    new List<Exception>();
                await RestorePopupStackAsync(
                    currentEntries,
                    exitedCount,
                    cleanupExceptions);

                throw Combine(
                    "Dismissing all popups failed and rollback also failed.",
                    exception,
                    cleanupExceptions);
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                _popups.Clear();
            }

            DisposeEntries(currentEntries);

            if (clearQueue)
            {
                CancelQueuedPopups();
            }

            NotifyChanged();

            if (processQueue)
            {
                await TryPresentNextQueuedPopupAsync();
            }
        }

        private async Task TryPresentNextQueuedPopupAsync()
        {
            while (true)
            {
                QueuedPopup queuedPopup = null;

                lock (_stateGate)
                {
                    while (_popupQueue.Count > 0)
                    {
                        QueuedPopup candidate = _popupQueue.Dequeue();

                        if (!candidate.IsCompleted)
                        {
                            queuedPopup = candidate;
                            break;
                        }

                        candidate.Dispose();
                    }
                }

                if (queuedPopup == null)
                {
                    NotifyChanged();
                    return;
                }

                try
                {
                    await PresentPopupCoreAsync(
                        queuedPopup.Request,
                        UIPopupPresentationMode.Stack,
                        queuedPopup.Token);
                    queuedPopup.TrySetResult();
                    return;
                }
                catch (OperationCanceledException exception)
                    when (queuedPopup.Token.IsCancellationRequested)
                {
                    queuedPopup.TrySetCanceled(
                        exception.CancellationToken);
                }
                catch (Exception exception)
                {
                    queuedPopup.TrySetException(exception);
                }
                finally
                {
                    queuedPopup.Dispose();
                }
            }
        }

        private static async Task RestorePopupStackAsync(
            Entry[] entries,
            int exitedCount,
            List<Exception> cleanupExceptions)
        {
            if (entries.Length == 0 || exitedCount == 0)
            {
                return;
            }

            int firstExitedIndex = entries.Length - exitedCount;

            for (int index = firstExitedIndex;
                 index < entries.Length;
                 index++)
            {
                Entry entry = entries[index];

                await TryCleanupAsync(
                    () => entry.Target.EnterAsync(
                        entry.CreateContext(UINavigationOperation.Resume),
                        CancellationToken.None),
                    cleanupExceptions);

                if (index < entries.Length - 1)
                {
                    await TryCleanupAsync(
                        () => entry.Target.PauseAsync(
                            entry.CreateContext(UINavigationOperation.Pause),
                            CancellationToken.None),
                        cleanupExceptions);
                }
            }
        }
    }
}
