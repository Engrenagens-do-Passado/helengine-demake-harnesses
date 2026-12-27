using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Helen;
public record Idea(string Id, string Kind, string Text, string Label, string Detail, string Source, DateOnly Date,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null);
public record Entry(Idea Copy, int Revision, string Status, DateTimeOffset Updated, string? Seal)
{
    public static string Hash(Idea idea, int revision) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { idea, revision }, JsonSerializerOptions.Web)));
    public bool Eligible() => Status == "approved" && Seal == Hash(Copy, Revision) && DeskRules.Valid(Copy);
}
public record Ledger(long Version, string Action, string? Target, DateTimeOffset Created, Entry[] Entries);
public record Decision(string Id, int Revision, string Action, string? Text, string? Title = null);
public record Result(int Status, string Message, Ledger? State = null);
public static class DeskRules
{
    public static readonly string[] Shows = ["relay", "duel", "route", "news"];
    public static int Limit(string kind) => kind switch {"show"=>30,"slide"=>150,_=>94};
    public const int TitleLimit=40;
    public static bool Valid(Idea x) =>
        x.Id is not null && Regex.IsMatch(x.Id, @"^[a-z0-9-]{2,52}$", RegexOptions.CultureInvariant) &&
        ((x.Kind == "show" && Shows.Contains(x.Id) || x.Kind == "news" && !Shows.Contains(x.Id)) && x.Title is null ||
        x.Kind == "slide" && !Shows.Contains(x.Id) && Good(x.Title,TitleLimit)) &&
        Good(x.Text, Limit(x.Kind)) && Good(x.Label, 68) && Good(x.Detail, 350) && Good(x.Source, 180) &&
        x.Date >= new DateOnly(2020, 1, 1) && x.Date <= DateOnly.FromDateTime(DateTime.UtcNow);
    public static bool Good(string? s, int limit) =>
        !string.IsNullOrWhiteSpace(s) && s.Length <= limit && s == s.Trim() &&
        !s.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format || c is '\u2028' or '\u2029');
    public static string Tidy(string? text) => (text ?? "").Trim().Normalize(NormalizationForm.FormC);
}

// Immutable versions double as a private audit log. The studio only consumes committed JSON.
public class DeskBook
{
    readonly string history;
    readonly object gate = new();
    Ledger current;
    public DeskBook(string root, Idea[] seed)
    {
        history = Path.Combine(root, "editions");
        Directory.CreateDirectory(history);
        current = ReadLast(history) ?? new Ledger(0, "empty", null, DateTimeOffset.UtcNow, []);
        if (current.Version == 0) AddDrafts(seed);
    }
    public static string? Latest(string history) =>
        Directory.Exists(history) ? Directory.EnumerateFiles(history, "*.json").MaxBy(x => x, StringComparer.Ordinal) : null;
    public static Ledger? ReadLast(string history)
    {
        var last = Latest(history);
        return last is null ? null : ReadVersion(last);
    }
    public static Ledger ReadVersion(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (!Path.GetFileNameWithoutExtension(path).EndsWith("-" + Convert.ToHexStringLower(SHA256.HashData(bytes)), StringComparison.Ordinal))
            throw new InvalidDataException("Ledger integrity");
        var value = JsonSerializer.Deserialize<Ledger>(bytes, JsonSerializerOptions.Web) ?? throw new InvalidDataException();
        if (value.Entries.DistinctBy(e => e.Copy.Id).Count() != value.Entries.Length) throw new InvalidDataException("Duplicate IDs");
        return value;
    }
    public Ledger View() { lock(gate) return current; }
    void Commit(string action, string? id, Entry[] entries)
    {
        var next = new Ledger(checked(current.Version + 1), action, id, DateTimeOffset.UtcNow, entries);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(next, JsonSerializerOptions.Web);
        var name = $"{next.Version:D12}-" + Convert.ToHexStringLower(SHA256.HashData(bytes));
        var record = Path.Combine(history, name + ".writing");
        using (var stream = new FileStream(record, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(true);
        }
        File.Move(record, Path.Combine(history, name + ".json"));
        current = next;
    }
    public int AddDrafts(Idea[] drafts)
    {
        lock (gate)
        {
            if (drafts.Length > 200 || drafts.Any(x => !DeskRules.Valid(x)) || drafts.DistinctBy(d => d.Id).Count()!=drafts.Length)
                throw new InvalidDataException("Invalid editorial proposals");
            var additions = drafts.Where(d => !current.Entries.Any(e=>e.Copy.Id == d.Id || string.Equals(e.Copy.Text, d.Text, StringComparison.OrdinalIgnoreCase)))
                .Select(d=>new Entry(d,1,"pending",DateTimeOffset.UtcNow,null)).ToArray();
            if (additions.Length > 0) Commit("proposed", null, [..current.Entries, ..additions]);
            return additions.Length;
        }
    }
    public Result Apply(Decision input)
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            var text = DeskRules.Tidy(input.Text);
            var title=string.IsNullOrWhiteSpace(input.Title)?null:DeskRules.Tidy(input.Title);
            if (input.Action is "new" or "new-slide")
            {
                var kind=input.Action=="new"?"news":"slide";
                if(!DeskRules.Good(text,DeskRules.Limit(kind)) || (kind=="slide" ? !DeskRules.Good(title,DeskRules.TitleLimit) : title!=null))
                    return new(422,"Confira o título e o limite de caracteres do texto.");
                if (current.Entries.Any(e=>string.Equals(e.Copy.Text,text,StringComparison.OrdinalIgnoreCase))) return new(409,"Esta frase já está na redação.");
                var custom = new Idea("h-" + Guid.NewGuid().ToString("N"), kind, text, kind=="slide"?"Slide da Helena":"Nota da Helena",
                    "Texto escrito no painel de produção.", "Helen of Code", DateOnly.FromDateTime(now.UtcDateTime),title);
                var fresh = new Entry(custom,1,"pending",now,null);
                Commit("new", custom.Id,[fresh, ..current.Entries]);
                return new(200,"Texto salvo para revisão.",current);
            }
            var i=Array.FindIndex(current.Entries, e=>e.Copy.Id==input.Id);
            if (i<0) return new(404,"Este texto não está na fila.");
            var prior=current.Entries[i];
            if (prior.Revision!=input.Revision) return new(409,"Este texto mudou em outra tela. Confira a versão nova antes de decidir.");
            if (input.Action != "save" && (input.Text != prior.Copy.Text || input.Title!=prior.Copy.Title)) return new(409,"A frase exibida mudou. Atualize a fila.");
            string status, message;
            var copy=prior.Copy;
            switch(input.Action)
            {
                case "approve" when prior.Status == "pending":
                    status="approved"; message="Aprovado para a grade."; break;
                case "reject" when prior.Status!="rejected":
                    status="rejected"; message="Recusado. Este texto ficou fora da grade."; break;
                case "return" when prior.Status!="pending":
                    status="pending"; message="De volta à revisão. Fora da grade."; break;
                case "save":
                    copy=copy with {Text=text, Title=title};
                    if (!DeskRules.Valid(copy)) return new(422,$"Use uma única linha de até {DeskRules.Limit(copy.Kind)} caracteres.");
                    if (copy.Text==prior.Copy.Text && copy.Title==prior.Copy.Title) return new(422,"Nenhuma mudança para salvar.");
                    if (current.Entries.Any(e=>e.Copy.Id!=input.Id && string.Equals(e.Copy.Text,copy.Text,StringComparison.OrdinalIgnoreCase)))
                        return new(409,"Esta frase já está na redação.");
                    status="pending"; message="Versão nova salva. Revise antes de aprovar."; break;
                default:return new(409,"A decisão já mudou. Atualize a fila.");
            }
            var revision=checked(prior.Revision+1);
            if (!DeskRules.Valid(copy)) return new(422,"Os dados da proposta estão incompletos.");
            var updated=new Entry(copy,revision,status,now,status=="approved"?Entry.Hash(copy,revision):null);
            var entries=current.Entries.ToArray();
            entries[i]=updated;
            Commit(input.Action,copy.Id,entries);
            return new(200,message,current);
        }
    }
}