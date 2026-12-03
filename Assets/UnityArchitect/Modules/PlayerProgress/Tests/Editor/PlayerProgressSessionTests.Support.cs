using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    public sealed partial class PlayerProgressSessionTests
    {
        private PlayerProgressSession CloudSession()
        {
            return new PlayerProgressSession(Registry(), _save,
                new PlayerProgressProfile("test", "ugs", "player", PlayerProgressProfileKind.Player));
        }

        private PlayerProgressSnapshot Replacement(int coins, int keys, int chapter,
            PlayerProgressSection opaque = null)
        {
            List<PlayerProgressSection> sections = new List<PlayerProgressSection>
            {
                Encode(_inventory.Id, new InventoryData { Coins = coins, Keys = keys }),
                Encode(_map.Id, new MapProgressData { Chapter = chapter })
            };
            if (opaque != null)
            {
                sections.Add(opaque);
            }
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections);
        }

        private PlayerProgressDataDefinition<InventoryData> InventoryDefinition()
        {
            return new PlayerProgressDataDefinition<InventoryData>("test.inventory", 1,
                () => new InventoryData(),
                data => data.Coins < 0 || data.Keys < 0 || data.Items == null ? "Invalid inventory." : null);
        }

        private PlayerProgressRegistry Registry()
        {
            PlayerProgressRegistry registry = null;
            registry = new PlayerProgressRegistry(_serializer, 8192, snapshot =>
            {
                InventoryData inventory = registry.Read(snapshot, _inventory);
                MapProgressData map = registry.Read(snapshot, _map);
                return (long)map.Chapter > (long)inventory.Keys + 1
                    ? "More keys are required for this chapter." : null;
            });
            registry.Register(_inventory);
            registry.Register(_map);
            return registry;
        }

        private PlayerProgressSession Session(PlayerProgressRegistry registry = null, string subject = "player")
        {
            return new PlayerProgressSession(registry ?? _registry, _save, Profile(subject));
        }

        private static PlayerProgressProfile Profile(string subject = "player")
        {
            return new PlayerProgressProfile("test", "local", subject, PlayerProgressProfileKind.Guest);
        }

        private PlayerProgressDraft CoinsDraft(int coins)
        {
            PlayerProgressDraft draft = _session.BeginEdit();
            InventoryData data = draft.Read(_inventory);
            data.Coins = coins;
            draft.Set(_inventory, data);
            return draft;
        }

        private PlayerProgressSection Encode<TData>(string id, TData data)
        {
            return new PlayerProgressSection(id, 1, _serializer.Serialize(data));
        }

        private async Task SeedAsync(IEnumerable<PlayerProgressSection> sections)
        {
            PlayerProgressLocalSession journal = new PlayerProgressLocalSession(_save, Profile(), 8192);
            await journal.OpenAsync();
            await journal.CheckpointAsync(new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections));
            await journal.CloseAsync();
        }

        private static PlayerProgressSection Find(PlayerProgressSnapshot snapshot, string id)
        {
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                if (section.Id == id)
                {
                    return section;
                }
            }
            throw new InvalidOperationException("Missing test section.");
        }

        private static TaskCompletionSource<bool> NewGate()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task ExpectFailure<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        [Serializable]
        private sealed class InventoryData
        {
            public int Coins;
            public int Keys;
            public int[] Items = Array.Empty<int>();
        }

        [Serializable]
        private sealed class MapProgressData
        {
            public int Chapter;
        }

        [Serializable]
        private sealed class CollectionData
        {
            public Dictionary<string, int[]> Owned = new Dictionary<string, int[]>();
        }

        private sealed class JsonSerializer : ISaveSerializer
        {
            internal int Serializations;
            internal int Deserializations;

            public byte[] Serialize<TValue>(TValue value)
            {
                Serializations++;
                return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
            }

            public TValue Deserialize<TValue>(byte[] data)
            {
                Deserializations++;
                try
                {
                    return JsonConvert.DeserializeObject<TValue>(Encoding.UTF8.GetString(data));
                }
                catch (JsonException exception)
                {
                    throw new InvalidOperationException("Invalid test JSON.", exception);
                }
            }
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            internal readonly Dictionary<string, byte[]> Values = new Dictionary<string, byte[]>();
            internal TaskCompletionSource<bool> WriteGate;
            internal TaskCompletionSource<bool> ReadGate;
            internal bool FailWrite;
            internal int Writes;

            public async Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                if (WriteGate != null)
                {
                    await WriteGate.Task;
                }
                if (FailWrite)
                {
                    throw new InvalidOperationException("Injected pre-commit write failure.");
                }
                Values[key] = data;
                Writes++;
            }

            public async Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
            {
                if (ReadGate != null)
                {
                    await ReadGate.Task;
                }
                return Values.TryGetValue(key, out byte[] data) ? data : null;
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
            {
                return TryReadAsync(key, cancellationToken);
            }

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(Values.ContainsKey(key));
            }

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }
    }
}
