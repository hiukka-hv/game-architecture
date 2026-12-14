using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService
    {
        public IInputSuspensionHandle AcquireSuspension()
        {
            ThrowIfDisposed();

            InputSuspensionHandle handle =
                new InputSuspensionHandle(this);

            // Registered first: disabling a map runs subscribers, and they must already see input as suspended.
            _activeSuspensions.Add(handle);

            if (_activeSuspensions.Count == 1)
            {
                try
                {
                    SuspendMapsCore();
                }
                catch
                {
                    _activeSuspensions.Remove(handle);
                    handle.Deactivate();
                    throw;
                }
            }

            return handle;
        }

        private void ReleaseSuspension(
            InputSuspensionHandle handle)
        {
            if (_disposed)
            {
                handle.Deactivate();
                return;
            }

            if (!_activeSuspensions.Contains(handle))
            {
                handle.Deactivate();
                return;
            }

            if (_activeSuspensions.Count > 1)
            {
                _activeSuspensions.Remove(handle);
                handle.Deactivate();
                return;
            }

            RestoreOwnedMapsCore();
            _activeSuspensions.Remove(handle);
            handle.Deactivate();
        }

        private void SuspendMapsCore()
        {
            List<IInputMap> disabledMaps = null;

            try
            {
                foreach (MapRegistration registration in
                         _mapLookup.Values)
                {
                    if (!registration.Map.IsEnabled)
                    {
                        continue;
                    }

                    registration.Map.Disable();

                    if (disabledMaps == null)
                    {
                        disabledMaps = new List<IInputMap>();
                    }

                    disabledMaps.Add(registration.Map);
                }
            }
            catch (Exception suspendException)
            {
                Exception rollbackException =
                    EnableMaps(disabledMaps);

                if (rollbackException == null)
                {
                    throw;
                }

                throw new AggregateException(
                    "Input suspension failed and map state could not be " +
                    "fully restored.",
                    suspendException,
                    rollbackException);
            }
        }

        private void RestoreOwnedMapsCore()
        {
            List<IInputMap> enabledMaps = null;

            try
            {
                foreach (MapRegistration registration in
                         _mapLookup.Values)
                {
                    if (!HasOwner(registration) ||
                        registration.Map.IsEnabled)
                    {
                        continue;
                    }

                    registration.Map.Enable();

                    if (enabledMaps == null)
                    {
                        enabledMaps = new List<IInputMap>();
                    }

                    enabledMaps.Add(registration.Map);
                }
            }
            catch (Exception restoreException)
            {
                Exception rollbackException =
                    DisableMaps(enabledMaps);

                if (rollbackException == null)
                {
                    throw;
                }

                throw new AggregateException(
                    "Input resume failed and suspended state could not be " +
                    "fully restored.",
                    restoreException,
                    rollbackException);
            }
        }
    }
}
