# Firebase Runtime

This shared runtime owns the process-wide `FirebaseApp` dependency check and
default-app initialization. Optional Firebase-backed modules must call this
runtime rather than initializing Firebase independently.

The runtime does not enable product data collection. Each product adapter is
responsible for applying its own fail-closed consent and platform defaults
before calling `InitializeAsync`.
