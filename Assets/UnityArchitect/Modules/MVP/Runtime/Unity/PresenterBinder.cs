using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.MVP
{
    /// <summary>
    /// Bridges serialized scene references to presenter construction through
    /// the scene service provider. The returned presenter becomes exclusively
    /// owned and disposed by the containing <see cref="ViewRoot"/>.
    /// </summary>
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

        /// <summary>
        /// Creates a presenter for this binder. Do not return a presenter
        /// instance shared with another view root or external owner.
        /// </summary>
        protected abstract IPresenter CreatePresenter(
            IServiceProvider serviceProvider);
    }
}
