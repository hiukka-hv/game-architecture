using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.MVP
{
    public abstract class PresenterBinder :
        MonoBehaviour
    {
        internal IPresenter Build(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            IPresenter presenter =
                CreatePresenter(
                    serviceProvider);

            if (presenter == null)
            {
                throw new InvalidOperationException(
                    $"Presenter binder '{GetType().FullName}' " +
                    "returned a null presenter.");
            }

            return presenter;
        }

        protected abstract IPresenter CreatePresenter(
            IServiceProvider serviceProvider);
    }
}