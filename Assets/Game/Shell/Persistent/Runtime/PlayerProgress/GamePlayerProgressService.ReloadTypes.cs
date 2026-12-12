using System;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    public sealed partial class GamePlayerProgressService
    {
        internal sealed class Reload
        {
            internal Reload(PlayerProgressSession original)
            {
                Original = original;
            }
            internal PlayerProgressSession Original { get; }
            internal PlayerProgressSession TargetSession { get; set; }
            internal PlayerProgressSnapshot Candidate { get; set; }
            internal bool IsCloudImport { get; set; }
            internal bool IsImportDurable { get; set; }
            internal PlayerProgressCloudReference CloudReference { get; set; }
            internal bool IsReplaced { get; set; }
            internal bool IsReopened { get; set; }
        }

        [Serializable]
        private sealed class ReloadBackup
        {
            public string SnapshotId;
            public long Revision;
            public ReloadBackupSection[] Sections;

            internal ReloadBackup(PlayerProgressCheckpoint checkpoint)
            {
                SnapshotId = checkpoint.Snapshot.Id;
                Revision = checkpoint.Revision;
                Sections = new ReloadBackupSection[checkpoint.Snapshot.Sections.Count];
                for (int index = 0; index < Sections.Length; index++)
                {
                    PlayerProgressSection section = checkpoint.Snapshot.Sections[index];
                    Sections[index] = new ReloadBackupSection
                    {
                        Id = section.Id,
                        SchemaVersion = section.SchemaVersion,
                        Payload = Convert.ToBase64String(section.CopyPayload())
                    };
                }
            }
        }

        [Serializable]
        private sealed class ReloadBackupSection
        {
            public string Id;
            public int SchemaVersion;
            public string Payload;
        }
    }
}
