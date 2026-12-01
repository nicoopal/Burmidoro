using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Burmidoro.Core
{
    public class TaskItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Title { get; set; }
        public int Estimate { get; set; } = 1;
        public int Done { get; set; }
        public bool Completed { get; set; }
        public DateTime Created { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }
    }

    public class TaskStore
    {
        static readonly string FilePath = Path.Combine(SettingsStore.Folder, "tareas.json");
        public List<TaskItem> Items { get; private set; } = new List<TaskItem>();
        public event EventHandler Changed;

        public TaskStore()
        {
            try
            {
                if (File.Exists(FilePath))
                    Items = JsonSerializer.Deserialize<List<TaskItem>>(File.ReadAllText(FilePath), SettingsStore.Json) ?? new List<TaskItem>();
            }
            catch { }
        }

        public TaskItem Find(string id) => id == null ? null : Items.FirstOrDefault(t => t.Id == id);

        public TaskItem Add(string title, int estimate)
        {
            var t = new TaskItem { Title = title.Trim(), Estimate = Math.Max(1, estimate) };
            Items.Add(t);
            Save();
            return t;
        }

        public void Remove(TaskItem t) { Items.Remove(t); Save(); }

        public void ClearCompleted() { Items.RemoveAll(t => t.Completed); Save(); }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Items, SettingsStore.Json));
            }
            catch { }
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
