using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceChatMessage
    {
        public string id, role, body, state, utc;
        public string providerId;
    }

    [Serializable]
    internal sealed class WorkspaceChatConversation
    {
        public string id, title, createdUtc, updatedUtc;
        public bool archived;
        public List<WorkspaceChatMessage> messages = new List<WorkspaceChatMessage>();
    }

    // Chat history is independent of continuous Task sessions.
    // Only explicit user actions and response events change this file.
    internal sealed class WorkspaceChatHistory
    {
        [Serializable]
        private sealed class Snapshot
        {
            public int version = 1;
            public List<WorkspaceChatConversation> conversations =
                new List<WorkspaceChatConversation>();
        }

        private const int MaxConversations = 100;
        private const int MaxMessagesPerConversation = 240;
        private const int MaxBodyCharacters = 16000;
        private const long MaxFileBytes = 16000000;
        private readonly List<WorkspaceChatConversation> items =
            new List<WorkspaceChatConversation>();
        private bool writable = true;
        private string error;

        internal IReadOnlyList<WorkspaceChatConversation> Items => items;
        internal string Error => error;

        private static string FilePath => WorkspaceStoragePaths.ChatHistoryPath;

        internal WorkspaceChatHistory() { Load(); }

        internal WorkspaceChatConversation Find(string id) =>
            items.Find(x => x.id == id);

        internal WorkspaceChatConversation Create()
        {
            if (!writable) throw new InvalidOperationException(
                "Chat store could not be safely read. Existing data was not overwritten.");
            var utc = DateTime.UtcNow.ToString("o");
            var conversation = new WorkspaceChatConversation
            {
                id = Guid.NewGuid().ToString("N"),
                title = "New conversation",
                createdUtc = utc,
                updatedUtc = utc
            };
            items.Insert(0, conversation);
            try { Save(); }
            catch
            {
                items.Remove(conversation);
                throw;
            }
            return conversation;
        }

        internal void Rename(string id, string title)
        {
            var conversation = Require(id);
            if (string.IsNullOrWhiteSpace(title)) return;
            conversation.title = title.Trim().Substring(0, Math.Min(title.Trim().Length, 100));
            Touch(conversation);
        }

        internal void Archive(string id)
        {
            var conversation = Require(id);
            conversation.archived = true;
            Touch(conversation);
        }

        internal void Delete(string id)
        {
            Require(id);
            items.RemoveAll(x => x.id == id);
            Save();
        }

        internal WorkspaceChatMessage AddMessage(string id, string role,
            string body, string state = "complete",
            string providerId = "")
        {
            var conversation = Require(id);
            if (conversation.messages.Count >= MaxMessagesPerConversation)
                throw new InvalidOperationException("Conversation reached its safe size limit. Create a new Chat.");
            var message = new WorkspaceChatMessage
            {
                id = Guid.NewGuid().ToString("N"), role = role,
                body = Bound(body), state = state, utc = DateTime.UtcNow.ToString("o"),
                providerId = providerId ?? ""
            };
            var previousTitle = conversation.title;
            var previousUpdated = conversation.updatedUtc;
            conversation.messages.Add(message);
            if (conversation.title == "New conversation" && role == "user")
            {
                var title = (body ?? "").Trim().Replace("\r", " ").Replace("\n", " ");
                if (title.Length > 62) title = title.Substring(0, 62) + "…";
                if (!string.IsNullOrEmpty(title)) conversation.title = title;
            }
            try { Touch(conversation); }
            catch
            {
                conversation.messages.Remove(message);
                conversation.title = previousTitle;
                conversation.updatedUtc = previousUpdated;
                throw;
            }
            return message;
        }

        internal void FinishMessage(string conversationId, string messageId,
            string body, string state)
        {
            var conversation = Require(conversationId);
            var message = conversation.messages.Find(x => x.id == messageId);
            if (message == null) return;
            message.body = Bound(body);
            message.state = state;
            Touch(conversation);
        }

        private WorkspaceChatConversation Require(string id)
        {
            if (!writable) throw new InvalidOperationException(
                "Chat store is read-only due to an earlier load error.");
            var conversation = Find(id);
            if (conversation == null || conversation.archived)
                throw new InvalidOperationException("Select an active conversation.");
            return conversation;
        }

        private static string Bound(string body) =>
            (body ?? "").Length <= MaxBodyCharacters ? (body ?? "") :
            body.Substring(0, MaxBodyCharacters) + "\n[Truncated]";

        private void Touch(WorkspaceChatConversation conversation)
        {
            conversation.updatedUtc = DateTime.UtcNow.ToString("o");
            Save();
        }

        private void Load()
        {
            var path = FilePath;
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return;
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    if (new FileInfo(candidate).Length > MaxFileBytes)
                        throw new InvalidDataException("Chat history exceeded the allowed size.");
                    var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(candidate));
                    if (snapshot == null || snapshot.version != 1 ||
                        snapshot.conversations == null ||
                        snapshot.conversations.Count > MaxConversations)
                        throw new InvalidDataException("Unexpected Chat store format.");
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var conversation in snapshot.conversations)
                    {
                        if (conversation == null || string.IsNullOrWhiteSpace(conversation.id) ||
                            !seen.Add(conversation.id) ||
                            conversation.messages == null ||
                            conversation.messages.Count > MaxMessagesPerConversation)
                            throw new InvalidDataException("Invalid conversation entry.");
                        foreach (var message in conversation.messages)
                        {
                            if (message == null || string.IsNullOrWhiteSpace(message.id))
                                throw new InvalidDataException("Invalid Chat message.");
                            message.body = Bound(message.body);
                            if (message.state == "running" || message.state == "streaming")
                                message.state = "interrupted";
                        }
                        items.Add(conversation);
                    }
                    error = candidate == path ? "" : "Recovered Chat history from backup.";
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                    ex is InvalidDataException)
                {
                    error = "Cannot safely read Chat history: " + ex.GetType().Name;
                    items.Clear();
                }
            }
            writable = false;
        }

        private void Save()
        {
            if (!writable) return;
            try
            {
                var path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var data = JsonUtility.ToJson(new Snapshot
                {
                    conversations = items
                }, true);
                var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, data);
                    if (File.Exists(path))
                        File.Replace(temporary, path, path + ".bak");
                    else File.Move(temporary, path);
                    error = "";
                }
                finally
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error = "Chat history save failed: " + ex.GetType().Name +
                    ". Do not close the Editor until storage is available.";
                Debug.LogWarning("[Unity AI Workspace] " + error);
                throw new IOException(error, ex);
            }
        }
    }
}
