# Unity Architect Player Progress

This package contains the PlayerProgress domain. Install it with Unity Architect
Save and supply the consumer's own local profile identity and storage
configuration. Authentication, cloud transports and Game Diagnostics are
separate integrations.

## Open and save a local profile

1. Configure Save in the consumer's composition root or Persistent scene scope.
   Resolve `ISaveSerializer` and `IVersionedSaveService` from that scope.
2. Define each feature's data with `PlayerProgressDataDefinition<T>`. Register
   the definitions and any snapshot validation in one `PlayerProgressRegistry`
   before creating the profile's `PlayerProgressSession`.
3. Open the session. Permit initialization only for a confirmed new local
   profile. A failed load must preserve the existing data for recovery.
4. Stage changes in a draft and commit with `persistBeforePublish: true` at the
   business commit point. Check the commit result before reporting success.
5. Close the session with its owning scope. Reopen the same profile identity to
   read the durable checkpoint.

Keep section IDs stable and provide a migration when changing a persisted schema.
