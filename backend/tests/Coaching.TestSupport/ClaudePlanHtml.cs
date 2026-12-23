using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Coaching.TestSupport;

/// <summary>
/// F15: trang HTML giáo án Claude cho test — khối &lt;script type="application/json" id="plan"&gt; rút gọn từ file mẫu thật 23/12/2026
/// (2 phase), tên học viên giả, không ảnh base64. <see cref="Standard"/> là file "sạch": mọi giá trị hệ thống nhận nguyên, mọi mã buổi là
/// kiểu buổi, mọi tiêu đề nhóm bổ sung xác định được, chỉ tiêu đọc rõ.
/// </summary>
public sealed class ClaudePlanHtml
{
    public string ClientName { get; set; } = "Nguyễn Văn Mẫu";

    /// <summary>"yyyy-MM-dd"; null = file không ghi ngày bắt đầu.</summary>
    public string? StartDate { get; set; } = "2026-11-10";

    /// <summary>true: kèm thuật ngữ, gói, cấp độ, tổng quan, thông tin coach (phần không thuộc phase).</summary>
    public bool WithExtras { get; set; } = true;

    public List<JsonObject> Phases { get; } = [];

    public static ClaudePlanHtml Standard()
    {
        var file = new ClaudePlanHtml();
        file.Phases.Add(ClaudePlan.Phase("Phase 2: Accumulation 2", 4, 5, "Recomposition", "Tập 5 buổi/tuần, nghỉ 2 ngày.")
            .AddSession(ClaudePlan.Session("p1_s1", "PULL", "Pull", "Back + Triceps")
                .AddExercise(ClaudePlan.Exercise("A. Rack Pull", "Barbell", 2, "6–8", "2", "120s")), 0)
            .AddSession(ClaudePlan.Session("p1_s2", "PUSH", "Push", "Chest + Shoulder + Biceps")
                .AddExercise(ClaudePlan.Exercise("A. Incline Chest Press", "Machine", 3, "8–10", "1", "120s")), 1)
            .AddSession(ClaudePlan.Session("p1_s3", "POS", "Posterior", "Reardelt + Hamstring + Abs")
                .AddExercise(ClaudePlan.Exercise("A. Romanian Deadlift", "Barbell", 3, "8–10", "2", "150s")), 2)
            .AddSession(ClaudePlan.Session("p1_s4", "PULL", "Pull 2", "Horizontal Pull + Traps + Triceps")
                .AddExercise(ClaudePlan.Exercise("A. T-Bar Row", "Machine", 3, "8–10", "1", "120s")), 4)
            .AddSession(ClaudePlan.Session("p1_s5", "PUSH", "Push 2", "Chest + Shoulder + Triceps")
                .AddExercise(ClaudePlan.Exercise("C1. Chest Dip", "Bodyweight", 2, "AMRAP", "1", "90s")), 5)
            .AddMeal(ClaudePlan.Meal("Wake Up Meal", "", "", ("25 gram", "Hạnh nhân")))
            .AddMeal(ClaudePlan.Meal("Meal 1", "07:00", "08:00", ("150 gram", "Cơm trắng"), ("3 quả", "Trứng gà (quả lớn ~50g)")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Pre-workout", ("Creatine", "5 gram")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Post-workout", ("Glutamine", "1 serving")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Vitamin hằng ngày", ("Vitamin D3 & K2", "1 pill")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Vi chất khác", ("Magnesium", "150mg")))
            .SetTargets("10,000–12,000", "3 lít", "5 gram"));
        file.Phases.Add(ClaudePlan.Phase("Phase 3: Intensification 1", 4, 5, "Weak point improvement", "Tập 5 buổi/tuần.")
            .AddSession(ClaudePlan.Session("p2_s1", "UPPER", "Upper 1", "Ngực + Lưng + Vai + Tay")
                .AddExercise(ClaudePlan.Exercise("A. Cable Crunch", "Cable", 3, "10–12", "1", "120s")), 0)
            .AddSession(ClaudePlan.Session("p2_s2", "LOWER", "Lower", "Chân")
                .AddExercise(ClaudePlan.Exercise("A. Leg Press", "Machine", 3, "8–10", "2", "150s")), 1)
            .AddSession(ClaudePlan.Session("p2_s3", "UPPER", "Upper 2", "Ngực + Vai")
                .AddExercise(ClaudePlan.Exercise("A. Incline Chest Press", "Machine", 3, "8–10", "1", "120s")), 2)
            .AddSession(ClaudePlan.Session("p2_s4", "UPPER", "Upper 3", "Xô + Tay trước")
                .AddExercise(ClaudePlan.Exercise("A. Lat Pulldown", "Cable", 3, "10–12", "1", "120s")), 3)
            .AddSession(ClaudePlan.Session("p2_s5", "UPPER", "Upper 4", "Ngực + Lưng")
                .AddExercise(ClaudePlan.Exercise("A. T-Bar Row", "Machine", 3, "8–10", "1", "120s")), 4)
            .AddMeal(ClaudePlan.Meal("Meal 1", "07:00", "08:00", ("150 gram", "Cơm trắng")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Pre-workout", ("Creatine", "5 gram")))
            .SetTargets("12,000–15,000", "3.5 lít", "5 gram"));
        return file;
    }

    public IReadOnlyList<string> PhaseNames() => Phases.Select(p => p["name"]!.GetValue<string>()).ToList();

    /// <summary>Tên bài (đã bỏ tiền tố thứ tự "A.", "C1.") + dụng cụ của mọi bài trong file, không trùng.</summary>
    public IReadOnlyList<(string Name, string Equipment)> Exercises() => Phases
        .SelectMany(p => p["sessions"]!.AsArray())
        .SelectMany(s => s!["exercises"]!.AsArray())
        .Select(e => (ClaudePlan.StripOrder(e!["name"]!.GetValue<string>()), e!["option"]!.GetValue<string>()))
        .Distinct()
        .ToList();

    /// <summary>Tên thực phẩm trong thực đơn + mã đơn vị suy ra từ lượng ghi lần đầu ("Gram" | "Piece" | "Spoon" | "Scoop" | "Teaspoon").</summary>
    public IReadOnlyList<(string Name, string Unit)> FoodsWithUnits() => Phases
        .SelectMany(p => p["nutrition"]!["meals"]!.AsArray())
        .SelectMany(m => m!["items"]!.AsArray())
        .Select(i => (Name: i![1]!.GetValue<string>(), Unit: UnitCodeOf(i![0]!.GetValue<string>())))
        .DistinctBy(f => f.Name)
        .ToList();

    public string ToJson()
    {
        var root = new JsonObject
        {
            ["mode"] = "client",
            ["client"] = new JsonObject
            {
                ["name"] = ClientName, ["startDate"] = StartDate, ["totalWeeks"] = 4, ["package"] = "20", ["level"] = "Trung cấp (1–3 năm)",
            },
            ["phases"] = new JsonArray(Phases.Select(p => (JsonNode?)p.DeepClone()).ToArray()),
        };
        if (WithExtras)
        {
            root["coach"] = new JsonObject { ["brand"] = "Online Physique Coaching", ["contactLabel"] = "Zalo coach", ["contact"] = "0900000000" };
            root["overview"] = new JsonObject { ["restDayShort"] = "Đi bộ 10,000–12,000 bước", ["duties"] = new JsonArray("Ghi set", "Check-in", "Review") };
            root["glossary"] = new JsonArray(new JsonObject
            {
                ["category"] = "Cơ bản", ["terms"] = new JsonArray(new JsonArray("RIR", "Reps in reserve", "Số rep còn lại")),
            });
            root["packages"] = new JsonArray(new JsonArray("20", "20 tuần"));
            root["levels"] = new JsonArray("Mới tập", "Trung cấp (1–3 năm)");
        }
        return root.ToJsonString();
    }

    /// <summary>Trang như Claude xuất: có script ngoài + script chạy (reader không được chạy/tải), khối dữ liệu ở giữa.</summary>
    public string ToHtml(string padding = "") =>
        "<!doctype html>\n<html lang=\"vi\"><head><meta charset=\"utf-8\"><title>Giáo án · " + ClientName + "</title>\n" +
        "<script src=\"https://cdn.example.invalid/app.js\"></script></head>\n<body><div id=\"root\"></div>\n" +
        "<script type=\"application/json\" id=\"plan\">" + ToJson() + "</script>\n" +
        "<script>document.getElementById('root').textContent = 'Giáo án';</script>\n" + padding + "</body></html>\n";

    public byte[] ToBytes() => Encoding.UTF8.GetBytes(ToHtml());

    /// <summary>File dung lượng ≥ <paramref name="bytes"/> (đệm bằng chú thích HTML sau khối dữ liệu).</summary>
    public byte[] ToBytes(int bytes)
    {
        var pad = Math.Max(0, bytes - Encoding.UTF8.GetByteCount(ToHtml()));
        return Encoding.UTF8.GetBytes(ToHtml("<!--" + new string('x', pad) + "-->"));
    }

    public static byte[] WithoutPlanBlock() => Encoding.UTF8.GetBytes(
        "<!doctype html><html><head><title>Ghi chú</title></head><body><p>Không có giáo án.</p><script>var plan = {};</script></body></html>");

    public static byte[] BrokenPlanBlock() => Encoding.UTF8.GetBytes(
        "<!doctype html><html><body><script type=\"application/json\" id=\"plan\">{\"phases\": [ {\"name\": \"Phase 2\", </script></body></html>");

    private static string UnitCodeOf(string quantity)
    {
        var word = Regex.Replace(quantity, @"^[\d.,\s–-]+", "").Trim().ToLowerInvariant();
        return word switch
        {
            "quả" or "qua" or "piece" => "Piece",
            "muỗng" or "spoon" => "Spoon",
            "scoop" => "Scoop",
            "thìa" or "teaspoon" => "Teaspoon",
            _ => "Gram",
        };
    }
}

/// <summary>F15: dựng từng phần của khối dữ liệu giáo án Claude (JSON node) — đúng tên trường của file mẫu.</summary>
public static class ClaudePlan
{
    public const string FileVideo = "https://www.youtube.com/watch?v=filevideo01";

    private static readonly Regex OrderPrefix = new(@"^[A-Z]\d*\.\s*", RegexOptions.CultureInvariant);

    public static string StripOrder(string name) => OrderPrefix.Replace(name.Trim(), "", 1);

    public static JsonObject Phase(string name, int weeks = 4, int n = 5, string? target = "Recomposition",
        string? note = "Tập 5 buổi/tuần, nghỉ 2 ngày.") => new()
    {
        ["name"] = name,
        ["short"] = "Phase",
        ["weeks"] = weeks,
        ["target"] = target,
        ["n"] = n,
        ["schedule"] = new JsonObject
        {
            ["days"] = new JsonArray(Enumerable.Repeat<JsonNode?>(null, 7).ToArray()),
            ["note"] = note,
        },
        ["sessions"] = new JsonArray(),
        ["targets"] = new JsonObject(),
        ["nutrition"] = new JsonObject
        {
            ["title"] = "Thực đơn",
            ["meals"] = new JsonArray(),
            ["expectedTotal"] = new JsonArray(230.5, 69.8, 173.1, 2242.6),
            ["suppGroups"] = new JsonArray(),
        },
    };

    public static JsonObject Session(string key, string code, string name, string? muscles = null) => new()
    {
        ["key"] = key, ["code"] = code, ["name"] = name, ["title"] = $"Buổi — {code}", ["muscles"] = muscles, ["exercises"] = new JsonArray(),
    };

    public static JsonObject Exercise(string name, string option, int sets = 3, string reps = "8–10", string rir = "2", string rest = "120s",
        string bench = "", string grip = "", string note = "", string video = FileVideo) => new()
    {
        ["name"] = name, ["option"] = option, ["sets"] = sets, ["reps"] = reps, ["rir"] = rir, ["rpe"] = "8", ["rest"] = rest,
        ["bench"] = bench, ["grip"] = grip, ["note"] = note, ["video"] = video,
    };

    /// <summary>Bữa: giờ "" = không ghi giờ; món ghi dạng mảng [lượng, tên, C, F, P, kcal] như file thật (macro trong file bị bỏ qua).</summary>
    public static JsonObject Meal(string name, string start, string end, params (string Quantity, string Food)[] items) => new()
    {
        ["name"] = name,
        ["time"] = new JsonArray(start, end),
        ["items"] = new JsonArray(items.Select(i => (JsonNode?)new JsonArray(i.Quantity, i.Food, 1.0, 1.0, 1.0, 10.0)).ToArray()),
    };

    public static JsonObject SupplementGroup(string title, params (string Name, string Dose)[] items) => new()
    {
        ["title"] = title,
        ["items"] = new JsonArray(items.Select(i => (JsonNode?)new JsonObject { ["name"] = i.Name, ["dose"] = i.Dose }).ToArray()),
    };

    /// <summary>Thêm buổi và xếp nó vào các thứ <paramref name="weekdays"/> (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public static JsonObject AddSession(this JsonObject phase, JsonObject session, params int[] weekdays)
    {
        phase["sessions"]!.AsArray().Add(session);
        var days = phase["schedule"]!["days"]!.AsArray();
        foreach (var day in weekdays)
            days[day] = session["key"]!.GetValue<string>();
        return phase;
    }

    public static JsonObject AddExercise(this JsonObject session, JsonObject exercise)
    {
        session["exercises"]!.AsArray().Add(exercise);
        return session;
    }

    public static JsonObject AddMeal(this JsonObject phase, JsonObject meal)
    {
        phase["nutrition"]!["meals"]!.AsArray().Add(meal);
        return phase;
    }

    public static JsonObject AddSupplementGroup(this JsonObject phase, JsonObject group)
    {
        phase["nutrition"]!["suppGroups"]!.AsArray().Add(group);
        return phase;
    }

    public static JsonObject SetTargets(this JsonObject phase, string? steps, string? water, string? salt)
    {
        phase["targets"] = new JsonObject { ["steps"] = steps, ["water"] = water, ["salt"] = salt };
        return phase;
    }

    public static JsonObject ClearMeals(this JsonObject phase)
    {
        phase["nutrition"]!["meals"] = new JsonArray();
        return phase;
    }

    public static JsonObject ClearSupplementGroups(this JsonObject phase)
    {
        phase["nutrition"]!["suppGroups"] = new JsonArray();
        return phase;
    }

    public static JsonObject SessionNamed(this JsonObject phase, string name) =>
        phase["sessions"]!.AsArray().Select(s => s!.AsObject()).Single(s => s["name"]!.GetValue<string>() == name);

    /// <summary>Bài đầu tiên có tên (bỏ tiền tố thứ tự) = <paramref name="name"/>.</summary>
    public static JsonObject ExerciseNamed(this JsonObject phase, string name) => phase["sessions"]!.AsArray()
        .SelectMany(s => s!["exercises"]!.AsArray())
        .Select(e => e!.AsObject())
        .First(e => StripOrder(e["name"]!.GetValue<string>()) == name);
}
