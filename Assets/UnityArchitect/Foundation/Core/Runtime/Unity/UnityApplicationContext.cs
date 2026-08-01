using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public sealed class UnityApplicationContext
    {
        public GameObject Host { get; }

        public Transform Root { get; }

        public bool IsValidation { get; }

        public UnityApplicationContext(
            GameObject host,
            Transform root,
            bool isValidation = false)
        {
            Host = host
                ?? throw new ArgumentNullException(nameof(host));

            Root = root
                ?? throw new ArgumentNullException(nameof(root));

            IsValidation = isValidation;
        }
    }
}
