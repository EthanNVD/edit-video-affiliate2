namespace CloneVoice.Core;

public sealed record QueuedScript(string Id, string Name, string VoiceId, string VoiceName, string Text,
    AppSettings Settings, string State = "pending", string? OutputId = null, string? Error = null,
    DateTimeOffset? StartedAt = null, DateTimeOffset? FinishedAt = null,
    string Kind = "text", int CueCount = 0, double MediaSeconds = 0);
public sealed record ScriptQueueSnapshot(bool Running, string State, string Message, string? CurrentId,
    IReadOnlyList<QueuedScript> Items);
/// <summary>Kind is "text" (read continuously) or "srt" (dub on subtitle timestamps).</summary>
public sealed record ScriptDraft(string Name, string VoiceId, string Text, double Speed, string Kind = "text");

/// <summary>Persistent sequential scripts; each script may use the service's parallel chunk workers.</summary>
public sealed class ScriptQueue
{
    public const int MaxBatch = 500;
    private readonly ApplicationService service;
    private readonly PortablePaths paths;
    private readonly object sync = new();
    private readonly List<QueuedScript> items;
    private CancellationTokenSource? operation;
    private string state = "idle";
    private string message = "Thêm kịch bản rồi bấm Chạy kế hoạch.";
    private string? currentId;
    private string FilePath => paths.Resolve("data/script-queue.json");

    public ScriptQueue(ApplicationService service, PortablePaths paths)
    {
        this.service = service;
        this.paths = paths;
        items = JsonStorage.Read(FilePath, new List<QueuedScript>(), maxBytes: null);
        foreach (var item in items) { PortablePaths.ValidateId(item.Id); PortablePaths.ValidateId(item.VoiceId); }
        if (items.Any(item => item.State == "running"))
        {
            for (var index = 0; index < items.Count; index++)
                if (items[index].State == "running") items[index] = items[index] with
                    { State = "pending", StartedAt = null, Error = "Lượt trước bị gián đoạn. Chạy kế hoạch để tạo lại kịch bản này." };
            Save();
            state = "paused";
            message = "Đã khôi phục danh sách. Bấm Chạy kế hoạch để tiếp tục các mục chưa xong.";
        }
    }

    public ScriptQueueSnapshot Snapshot
    { get { lock (sync) return new(operation is not null, state, message, currentId, items.ToArray()); } }

    public QueuedScript Get(string id)
    {
        PortablePaths.ValidateId(id);
        lock (sync) return items.FirstOrDefault(item => item.Id == id) ?? throw new KeyNotFoundException("Không tìm thấy kịch bản.");
    }

    public void Put(string? id, string name, string voiceId, string text, AppSettings settings)
    {
        settings = ApplicationService.ValidateSettings(settings);
        var entry = Validate(new ScriptDraft(name, voiceId, text, settings.Speed), settings);
        lock (sync)
        {
            var index = id is null ? -1 : items.FindIndex(item => item.Id == id);
            if (id is not null && index < 0) throw new KeyNotFoundException("Không tìm thấy kịch bản.");
            if (index >= 0) EnsureNotRunning(items[index]);
            if (index >= 0 && items[index].State == "completed") throw new InvalidOperationException("Kịch bản đã xong. Thêm bản mới để tạo nội dung khác.");
            entry = entry with { Id = id ?? entry.Id };
            var previous = index >= 0 ? items[index] : null;
            if (index < 0) items.Add(entry); else items[index] = entry;
            try { Save(); }
            catch { if (index < 0) items.Remove(entry); else items[index] = previous!; throw; }
        }
    }

    /// <summary>Adds many scripts atomically: either every entry is valid and saved, or none is.</summary>
    public int AddMany(IReadOnlyList<ScriptDraft> drafts, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        if (drafts.Count == 0) throw new ArgumentException("Chưa có kịch bản nào để thêm.");
        if (drafts.Count > MaxBatch) throw new ArgumentException($"Mỗi lần thêm tối đa {MaxBatch} kịch bản.");
        settings = ApplicationService.ValidateSettings(settings);
        var entries = new List<QueuedScript>(drafts.Count);
        for (var index = 0; index < drafts.Count; index++)
        {
            try { entries.Add(Validate(drafts[index], settings)); }
            catch (Exception error) when (error is ArgumentException or KeyNotFoundException)
            { throw new ArgumentException($"Kịch bản thứ {index + 1}: {error.Message}", error); }
        }
        // Allowed while the plan runs: the run loop picks up new pending items after the current one.
        lock (sync)
        {
            var count = items.Count;
            items.AddRange(entries);
            try { Save(); }
            catch { items.RemoveRange(count, entries.Count); throw; }
        }
        return entries.Count;
    }

    /// <summary>Quick inline edit from the plan table. Null fields keep their value.</summary>
    public void Update(string id, string? name, string? voiceId, string? text, double? speed)
    {
        PortablePaths.ValidateId(id);
        QueuedScript current;
        lock (sync) current = items.FirstOrDefault(item => item.Id == id) ?? throw new KeyNotFoundException("Không tìm thấy kịch bản.");
        if (current.State == "completed") throw new InvalidOperationException("Kịch bản đã xong. Thêm bản mới để tạo nội dung khác.");
        var settings = current.Settings with { Speed = speed ?? current.Settings.Speed };
        var entry = Validate(new ScriptDraft(name ?? current.Name, voiceId ?? current.VoiceId, text ?? current.Text, settings.Speed, current.Kind), settings)
            with { Id = id };
        lock (sync)
        {
            var index = items.FindIndex(item => item.Id == id);
            if (index < 0) throw new KeyNotFoundException("Không tìm thấy kịch bản.");
            EnsureNotRunning(items[index]);
            var previous = items[index];
            // Editing an item that failed puts it back in line.
            items[index] = entry with { State = previous.State == "error" ? "pending" : previous.State };
            try { Save(); } catch { items[index] = previous; throw; }
        }
    }

    public void Change(string id, string action)
    {
        PortablePaths.ValidateId(id);
        lock (sync)
        {
            var index = items.FindIndex(item => item.Id == id);
            if (index < 0) throw new KeyNotFoundException("Không tìm thấy kịch bản.");
            // Reordering around the running item is harmless; removing or resetting it is not.
            if (action is "remove" or "retry") EnsureNotRunning(items[index]);
            var previous = items.ToArray();
            switch (action)
            {
                case "remove": items.RemoveAt(index); break;
                case "up" when index > 0: (items[index - 1], items[index]) = (items[index], items[index - 1]); break;
                case "down" when index < items.Count - 1: (items[index + 1], items[index]) = (items[index], items[index + 1]); break;
                case "top" when index > 0: { var item = items[index]; items.RemoveAt(index); items.Insert(0, item); break; }
                case "retry" when items[index].State is "error" or "completed":
                    items[index] = items[index] with { State = "pending", Error = null, OutputId = null, StartedAt = null, FinishedAt = null }; break;
                default: throw new ArgumentException("Thao tác kế hoạch không hợp lệ.");
            }
            try { Save(); } catch { items.Clear(); items.AddRange(previous); throw; }
        }
    }

    /// <summary>Removes completed items (their WAV files stay in the output library) or every item.</summary>
    public int Clear(string scope)
    {
        lock (sync)
        {
            var previous = items.ToArray();
            var removed = scope switch
            {
                "completed" => items.RemoveAll(item => item.State == "completed"),
                // The script being generated right now stays until it finishes.
                "all" => items.RemoveAll(item => item.State != "running"),
                _ => throw new ArgumentException("Phạm vi xóa không hợp lệ.")
            };
            try { Save(); } catch { items.Clear(); items.AddRange(previous); throw; }
            return removed;
        }
    }

    public async Task RunAsync(CancellationToken token)
    {
        CancellationTokenSource active;
        lock (sync)
        {
            EnsureIdle();
            if (!items.Any(item => item.State == "pending")) throw new InvalidOperationException("Chưa có kịch bản chờ chạy.");
            active = CancellationTokenSource.CreateLinkedTokenSource(token);
            operation = active;
            state = "running";
            message = "Đang chạy các kịch bản theo thứ tự.";
        }
        try
        {
            while (true)
            {
                QueuedScript entry;
                int position, total;
                lock (sync)
                {
                    active.Token.ThrowIfCancellationRequested();
                    var next = items.FindIndex(item => item.State == "pending");
                    if (next < 0) break;
                    entry = items[next] with { State = "running", Error = null, StartedAt = DateTimeOffset.Now, FinishedAt = null };
                    items[next] = entry;
                    currentId = entry.Id;
                    position = items.Count(item => item.State is "completed" or "error") + 1;
                    total = items.Count(item => item.State is "pending" or "running" or "completed" or "error");
                    message = $"Đang tạo {position}/{total}: {entry.Name}";
                    Save();
                }
                try
                {
                    // The run uses the current device/quality/parallel settings so one choice applies to the
                    // whole plan; each script keeps only its own voice, text and reading speed.
                    var request = new GenerationRequest(entry.VoiceId, entry.Text, entry.Name, entry.Settings.Speed);
                    var result = entry.Kind == "srt"
                        ? await service.GenerateSrtAsync(request, active.Token)
                        : await service.GenerateAsync(request, active.Token);
                    lock (sync)
                    {
                        var index = items.FindIndex(item => item.Id == entry.Id);
                        items[index] = entry with { State = "completed", OutputId = result.Id, FinishedAt = DateTimeOffset.Now };
                        Save();
                    }
                }
                catch (OperationCanceledException) when (active.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    lock (sync)
                    {
                        var index = items.FindIndex(item => item.Id == entry.Id);
                        // A published result must not be rerun because only queue persistence failed.
                        if (items[index].State == "completed") throw;
                        items[index] = entry with { State = "error", Error = error.Message, FinishedAt = DateTimeOffset.Now };
                        Save();
                    }
                }
            }
            lock (sync)
            {
                state = "completed";
                message = items.Any(item => item.State == "error")
                    ? "Đã chạy hết kế hoạch; có mục lỗi cần xem lại." : "Đã chạy xong toàn bộ kế hoạch.";
            }
        }
        catch (OperationCanceledException) when (active.IsCancellationRequested)
        {
            lock (sync)
            {
                state = "paused";
                message = "Đã dừng kế hoạch. Bấm Chạy kế hoạch để tiếp tục; kịch bản dở sẽ tạo lại từ đầu.";
            }
        }
        catch
        {
            lock (sync) { state = "error"; message = "Kế hoạch gặp lỗi. Danh sách đã lưu được giữ để tiếp tục."; }
            throw;
        }
        finally
        {
            lock (sync)
            {
                try
                {
                    for (var index = 0; index < items.Count; index++)
                        if (items[index].State == "running") items[index] = items[index] with { State = "pending", StartedAt = null };
                    Save();
                }
                finally { currentId = null; operation = null; active.Dispose(); }
            }
        }
    }

    public void Cancel()
    {
        lock (sync)
        {
            if (operation is not null)
            {
                state = "stopping";
                message = "Đang dừng kịch bản hiện tại và kế hoạch…";
                operation.Cancel();
            }
        }
        service.Cancel();
    }

    private QueuedScript Validate(ScriptDraft draft, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var text = draft.Text?.Trim() ?? "";
        if (text.Length == 0) throw new ArgumentException("Nhập nội dung kịch bản.");
        var kind = draft.Kind is "srt" ? "srt" : draft.Kind is null or "" or "text" ? "text" : throw new ArgumentException("Loại kịch bản không hợp lệ.");
        var cueCount = 0;
        var mediaSeconds = 0.0;
        if (kind == "srt")
        {
            var cues = SrtParser.Parse(text);
            cueCount = cues.Count(cue => cue.Text.Length > 0);
            mediaSeconds = cues.Max(cue => cue.End);
        }
        var name = (draft.Name ?? "").Trim();
        if (name.Length == 0) name = kind == "srt" ? "Phụ đề " + DateTimeOffset.Now.ToString("dd-MM HH-mm") : FirstLine(text);
        if (name.Length > 150 || name.Any(char.IsControl))
            throw new ArgumentException("Tên kịch bản cần từ 1 đến 150 ký tự và không chứa ký tự điều khiển.");
        if (!double.IsFinite(draft.Speed) || draft.Speed is < 0.5 or > 2) throw new ArgumentException("Tốc độ đọc phải từ 0,5 đến 2.");
        var voiceName = service.ResolveVoiceName(draft.VoiceId);
        return new QueuedScript(Guid.NewGuid().ToString("N"), name, draft.VoiceId, voiceName, text, settings with { Speed = draft.Speed },
            Kind: kind, CueCount: cueCount, MediaSeconds: mediaSeconds);
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n', 2)[0].Trim();
        return line.Length <= 80 ? line : line[..80].TrimEnd() + "…";
    }

    private static void EnsureNotRunning(QueuedScript item)
    {
        if (item.State == "running")
            throw new InvalidOperationException("Kịch bản này đang được tạo. Hãy chờ xong hoặc dừng kế hoạch rồi sửa.");
    }

    private void EnsureIdle()
    { if (operation is not null) throw new InvalidOperationException("Hãy dừng kế hoạch trước khi sửa danh sách."); }
    private void Save() => JsonStorage.Write(FilePath, items);
}
