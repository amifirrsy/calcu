using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

class Fraction : IEquatable<Fraction>
{
    private int numerator;
    private int denominator;

    public int Numerator => numerator;
    public int Denominator => denominator;

    public Fraction(int numerator, int denominator)
    {
        if (denominator == 0)
            throw new ArgumentException("Знаменатель не может быть равен нулю!");

        this.numerator = numerator;
        this.denominator = denominator;

        Simplify();
    }

    private static int GCD(int a, int b)
    {
        a = Math.Abs(a);
        b = Math.Abs(b);

        while (b != 0)
        {
            int temp = b;
            b = a % b;
            a = temp;
        }

        return a;
    }

    public void Simplify()
    {
        int gcd = GCD(numerator, denominator);

        if (gcd != 0)
        {
            numerator /= gcd;
            denominator /= gcd;
        }

        if (denominator < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }
    }

    public Fraction Add(Fraction other) =>
        new Fraction(numerator * other.denominator + other.numerator * denominator, denominator * other.denominator);

    public Fraction Subtract(Fraction other) =>
        new Fraction(numerator * other.denominator - other.numerator * denominator, denominator * other.denominator);

    public Fraction Multiply(Fraction other) =>
        new Fraction(numerator * other.numerator, denominator * other.denominator);

    public Fraction Divide(Fraction other)
    {
        if (other.numerator == 0)
            throw new DivideByZeroException("Делить на ноль нельзя!");

        return new Fraction(numerator * other.denominator, denominator * other.numerator);
    }

    public int Compare(Fraction other)
    {
        long left = (long)numerator * other.denominator;
        long right = (long)other.numerator * denominator;
        return left.CompareTo(right);
    }

    public string ToMixedNumber()
    {
        int whole = numerator / denominator;
        int remainder = Math.Abs(numerator % denominator);

        if (remainder == 0)
            return whole.ToString();

        if (whole == 0)
            return $"{numerator}/{denominator}";

        return $"{whole} {remainder}/{denominator}";
    }

    public double ToDecimal() => (double)numerator / denominator;

    public Fraction Power(int exponent)
    {
        if (exponent == 0)
            return new Fraction(1, 1);

        if (exponent < 0)
        {
            if (numerator == 0)
                throw new DivideByZeroException("Нельзя возвести ноль в отрицательную степень!");

            int absExp = -exponent;
            return new Fraction((int)Math.Pow(denominator, absExp), (int)Math.Pow(numerator, absExp));
        }

        return new Fraction((int)Math.Pow(numerator, exponent), (int)Math.Pow(denominator, exponent));
    }

    public Fraction Reciprocal()
    {
        if (numerator == 0)
            throw new DivideByZeroException("Обратной дроби для нуля не существует!");

        return new Fraction(denominator, numerator);
    }

    public bool IsProper() => Math.Abs(numerator) < denominator;
    public bool IsImproper() => Math.Abs(numerator) >= denominator;

    public static Fraction operator +(Fraction a, Fraction b) => a.Add(b);
    public static Fraction operator -(Fraction a, Fraction b) => a.Subtract(b);
    public static Fraction operator *(Fraction a, Fraction b) => a.Multiply(b);
    public static Fraction operator /(Fraction a, Fraction b) => a.Divide(b);

    public static bool operator ==(Fraction? a, Fraction? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        return a.numerator == b.numerator && a.denominator == b.denominator;
    }

    public static bool operator !=(Fraction? a, Fraction? b) => !(a == b);

    public bool Equals(Fraction? other) =>
        other is not null && numerator == other.numerator && denominator == other.denominator;

    public override bool Equals(object? obj) => obj is Fraction other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(numerator, denominator);

    public override string ToString() =>
        denominator == 1 ? numerator.ToString() : $"{numerator}/{denominator}";
}

class CalcRequest
{
    public string Op { get; set; } = "add";
    public int Num1 { get; set; }
    public int Den1 { get; set; } = 1;
    public int Num2 { get; set; }
    public int Den2 { get; set; } = 1;
    public int Exp { get; set; } = 2;
}

class Program
{
    static readonly List<string> History = new List<string>();
    const string Url = "http://localhost:5050/";

    static async Task Main()
    {
        using var listener = new HttpListener();
        listener.Prefixes.Add(Url);
        listener.Start();

        Console.WriteLine("================================================");
        Console.WriteLine("  DOTA 2 FRACTION CALCULATOR — СЕРВЕР ЗАПУЩЕН  ");
        Console.WriteLine($"  Адрес: {Url}");
        Console.WriteLine("  Нажмите Ctrl+C для остановки");
        Console.WriteLine("================================================");

        TryOpenBrowser(Url);

        while (true)
        {
            var context = await listener.GetContextAsync();
            _ = Task.Run(() => HandleRequestAsync(context));
        }
    }

    static void TryOpenBrowser(string url)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
                Process.Start("open", url);
            else if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else if (OperatingSystem.IsLinux())
                Process.Start("xdg-open", url);
        }
        catch { }
    }

    static async Task HandleRequestAsync(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;

        try
        {
            if (req.HttpMethod == "GET" && req.Url?.AbsolutePath == "/")
            {
                byte[] buffer = Encoding.UTF8.GetBytes(HtmlPage);
                res.ContentType = "text/html; charset=utf-8";
                res.ContentLength64 = buffer.Length;
                await res.OutputStream.WriteAsync(buffer);
            }
            else if (req.HttpMethod == "POST" && req.Url?.AbsolutePath == "/api/calc")
            {
                using var reader = new StreamReader(req.InputStream, req.ContentEncoding);
                string body = await reader.ReadToEndAsync();
                var data = JsonSerializer.Deserialize<CalcRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }) ?? new CalcRequest();

                var responseObj = ExecuteCalculation(data);
                string json = JsonSerializer.Serialize(responseObj);
                byte[] buffer = Encoding.UTF8.GetBytes(json);

                res.ContentType = "application/json; charset=utf-8";
                res.ContentLength64 = buffer.Length;
                await res.OutputStream.WriteAsync(buffer);
            }
            else if (req.HttpMethod == "POST" && req.Url?.AbsolutePath == "/api/clear")
            {
                lock (History) History.Clear();
                byte[] buffer = Encoding.UTF8.GetBytes("{\"ok\":true}");
                res.ContentType = "application/json; charset=utf-8";
                res.ContentLength64 = buffer.Length;
                await res.OutputStream.WriteAsync(buffer);
            }
            else
            {
                res.StatusCode = 404;
            }
        }
        catch (Exception ex)
        {
            string errJson = JsonSerializer.Serialize(new { ok = false, error = ex.Message });
            byte[] buffer = Encoding.UTF8.GetBytes(errJson);
            res.StatusCode = 400;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer);
        }
        finally
        {
            res.Close();
        }
    }

    static object ExecuteCalculation(CalcRequest req)
    {
        Fraction f1 = new Fraction(req.Num1, req.Den1);
        Fraction? f2 = null;

        bool isBinary = req.Op is "add" or "sub" or "mul" or "div" or "cmp";
        if (isBinary)
            f2 = new Fraction(req.Num2, req.Den2);

        string mainResult = "";
        string record = "";
        Fraction? resFrac = null;

        switch (req.Op)
        {
            case "add":
                resFrac = f1 + f2!;
                mainResult = resFrac.ToString();
                record = $"{f1} + {f2} = {mainResult}";
                break;
            case "sub":
                resFrac = f1 - f2!;
                mainResult = resFrac.ToString();
                record = $"{f1} - {f2} = {mainResult}";
                break;
            case "mul":
                resFrac = f1 * f2!;
                mainResult = resFrac.ToString();
                record = $"{f1} × {f2} = {mainResult}";
                break;
            case "div":
                resFrac = f1 / f2!;
                mainResult = resFrac.ToString();
                record = $"{f1} ÷ {f2} = {mainResult}";
                break;
            case "cmp":
                int cmp = f1.Compare(f2!);
                string sign = cmp > 0 ? ">" : (cmp < 0 ? "<" : "==");
                string eqText = f1 == f2! ? "Равны (==)" : "Не равны (!=)";
                mainResult = $"{f1} {sign} {f2}";
                record = $"{f1} {sign} {f2} ({eqText})";
                break;
            case "simplify":
                resFrac = f1;
                string kind = f1.IsProper() ? "Правильная дробь" : "Неправильная дробь";
                mainResult = $"{f1} ({kind})";
                record = $"Сокращение {req.Num1}/{req.Den1} → {mainResult}";
                break;
            case "mixed":
                resFrac = f1;
                mainResult = f1.ToMixedNumber();
                record = $"Смешанное число для {f1} = {mainResult}";
                break;
            case "decimal":
                resFrac = f1;
                mainResult = f1.ToDecimal().ToString("0.######", CultureInfo.InvariantCulture);
                record = $"Десятичная запись {f1} = {mainResult}";
                break;
            case "power":
                resFrac = f1.Power(req.Exp);
                mainResult = resFrac.ToString();
                record = $"({f1})^{req.Exp} = {mainResult}";
                break;
            case "reciprocal":
                resFrac = f1.Reciprocal();
                mainResult = resFrac.ToString();
                record = $"Обратная для {f1} = {mainResult}";
                break;
            default:
                throw new ArgumentException("Неизвестная операция.");
        }

        List<string> snapshot;
        lock (History)
        {
            History.Insert(0, record);
            if (History.Count > 25) History.RemoveAt(History.Count - 1);
            snapshot = new List<string>(History);
        }

        return new
        {
            ok = true,
            mainResult,
            num = resFrac?.Numerator,
            den = resFrac?.Denominator,
            mixed = resFrac?.ToMixedNumber() ?? "-",
            dec = resFrac != null ? resFrac.ToDecimal().ToString("0.######", CultureInfo.InvariantCulture) : "-",
            proper = resFrac != null ? (resFrac.IsProper() ? "Правильная" : "Неправильная") : "-",
            record,
            history = snapshot
        };
    }

    const string HtmlPage = """
<!DOCTYPE html>
<html lang="ru">
<head>
<meta charset="UTF-8" />
<meta name="viewport" content="width=device-width, initial-scale=1.0" />
<title>Dota 2 — Калькулятор Дробей (C#)</title>
<link href="https://fonts.googleapis.com/css2?family=Cinzel:wght@600;800&family=JetBrains+Mono:wght@500;700&family=Inter:wght@400;600&display=swap" rel="stylesheet">
<style>
  :root {
    --bg: #0c0e12;
    --panel: #141820;
    --panel-border: #2c3340;
    --gold: #d4af37;
    --gold-glow: rgba(212, 175, 55, 0.25);
    --dire: #c23c2a;
    --dire-glow: rgba(194, 60, 42, 0.35);
    --radiant: #4caf50;
    --text: #e4e7ec;
    --muted: #8b95a5;
  }
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body {
    background: radial-gradient(circle at top, #1d1416 0%, var(--bg) 55%);
    color: var(--text);
    font-family: 'Inter', sans-serif;
    min-height: 100vh;
    padding: 24px 16px;
  }
  .container { max-width: 960px; margin: 0 auto; }
  header {
    text-align: center;
    padding-bottom: 18px;
    border-bottom: 1px solid var(--panel-border);
    margin-bottom: 20px;
  }
  .badge {
    display: inline-block;
    font-size: 11px;
    letter-spacing: 2px;
    text-transform: uppercase;
    color: var(--gold);
    border: 1px solid rgba(212,175,55,0.4);
    padding: 3px 10px;
    border-radius: 3px;
    margin-bottom: 8px;
    background: rgba(212,175,55,0.08);
  }
  h1 {
    font-family: 'Cinzel', serif;
    font-size: 28px;
    letter-spacing: 2px;
    text-transform: uppercase;
    background: linear-gradient(180deg, #fff5d6 0%, var(--gold) 100%);
    -webkit-background-clip: text;
    -webkit-text-fill-color: transparent;
  }
  .runes {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    justify-content: center;
    margin-bottom: 20px;
  }
  .rune-btn {
    background: #181d26;
    border: 1px solid var(--panel-border);
    color: var(--muted);
    padding: 6px 12px;
    font-family: 'JetBrains Mono', monospace;
    font-size: 12px;
    cursor: pointer;
    border-radius: 4px;
    transition: 0.15s;
  }
  .rune-btn:hover { border-color: var(--gold); color: var(--gold); }
  .grid {
    display: grid;
    grid-template-columns: 1fr auto 1fr;
    gap: 16px;
    align-items: center;
    margin-bottom: 20px;
  }
  @media (max-width: 720px) {
    .grid { grid-template-columns: 1fr; }
  }
  .card {
    background: linear-gradient(180deg, #191e28 0%, var(--panel) 100%);
    border: 1px solid var(--panel-border);
    border-radius: 6px;
    padding: 18px;
    box-shadow: 0 10px 30px rgba(0,0,0,0.5);
  }
  .card.radiant { border-top: 2px solid var(--gold); }
  .card.dire { border-top: 2px solid var(--dire); transition: opacity 0.2s; }
  .card.disabled { opacity: 0.35; pointer-events: none; }
  .card-title {
    font-family: 'Cinzel', serif;
    font-size: 13px;
    letter-spacing: 1.5px;
    color: var(--muted);
    text-transform: uppercase;
    margin-bottom: 14px;
    text-align: center;
  }
  .frac-box {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 10px;
  }
  .frac-input {
    width: 120px;
    background: #0b0d11;
    border: 1px solid #353d4d;
    color: #fff;
    font-family: 'JetBrains Mono', monospace;
    font-size: 22px;
    font-weight: 700;
    text-align: center;
    padding: 8px;
    border-radius: 4px;
  }
  .frac-input:focus { outline: none; border-color: var(--gold); box-shadow: 0 0 10px var(--gold-glow); }
  .frac-bar {
    width: 140px;
    height: 3px;
    background: linear-gradient(90deg, transparent, var(--gold), transparent);
  }
  .dire .frac-bar {
    background: linear-gradient(90deg, transparent, var(--dire), transparent);
  }
  .op-badge {
    font-family: 'Cinzel', serif;
    font-size: 26px;
    font-weight: 800;
    color: var(--gold);
    text-align: center;
    min-width: 48px;
  }
  .skills-section { margin-bottom: 20px; }
  .section-label {
    font-family: 'Cinzel', serif;
    font-size: 12px;
    letter-spacing: 1.5px;
    color: var(--muted);
    text-transform: uppercase;
    margin-bottom: 10px;
  }
  .skills-row {
    display: grid;
    grid-template-columns: repeat(5, 1fr);
    gap: 10px;
    margin-bottom: 12px;
  }
  @media (max-width: 640px) {
    .skills-row { grid-template-columns: repeat(2, 1fr); }
  }
  .skill-btn {
    position: relative;
    background: linear-gradient(180deg, #222834 0%, #141820 100%);
    border: 1px solid #3a4252;
    color: var(--text);
    padding: 12px 8px;
    border-radius: 5px;
    cursor: pointer;
    text-align: center;
    transition: 0.15s;
  }
  .skill-btn:hover { border-color: var(--gold); transform: translateY(-1px); }
  .skill-btn.active {
    border-color: var(--gold);
    box-shadow: 0 0 16px var(--gold-glow), inset 0 0 12px rgba(212,175,55,0.15);
  }
  .hotkey {
    position: absolute;
    top: 4px;
    left: 6px;
    font-family: 'JetBrains Mono', monospace;
    font-size: 10px;
    color: var(--gold);
    background: #0b0d11;
    border: 1px solid #3a4252;
    padding: 1px 5px;
    border-radius: 3px;
  }
  .skill-sym {
    font-family: 'JetBrains Mono', monospace;
    font-size: 20px;
    font-weight: 700;
    color: var(--gold);
    display: block;
    margin-bottom: 2px;
  }
  .skill-name { font-size: 12px; color: var(--muted); }
  .exp-bar {
    display: none;
    align-items: center;
    gap: 10px;
    margin-bottom: 14px;
    background: #141820;
    border: 1px solid var(--panel-border);
    padding: 10px 14px;
    border-radius: 5px;
  }
  .exp-bar.visible { display: flex; }
  .cast-btn {
    width: 100%;
    padding: 14px;
    font-family: 'Cinzel', serif;
    font-size: 16px;
    font-weight: 800;
    letter-spacing: 2px;
    text-transform: uppercase;
    color: #fff;
    background: linear-gradient(180deg, #b83726 0%, #7d1f14 100%);
    border: 1px solid #e05a47;
    border-radius: 5px;
    cursor: pointer;
    box-shadow: 0 4px 20px var(--dire-glow);
    transition: 0.15s;
    margin-bottom: 20px;
  }
  .cast-btn:hover { filter: brightness(1.12); }
  .result-panel {
    background: #12161d;
    border: 1px solid var(--gold);
    box-shadow: 0 0 24px rgba(212,175,55,0.12);
    border-radius: 6px;
    padding: 18px;
    margin-bottom: 20px;
  }
  .result-main {
    font-family: 'JetBrains Mono', monospace;
    font-size: 26px;
    font-weight: 700;
    color: var(--gold);
    text-align: center;
    margin: 8px 0 14px;
  }
  .stats-grid {
    display: grid;
    grid-template-columns: repeat(3, 1fr);
    gap: 10px;
    border-top: 1px solid var(--panel-border);
    padding-top: 12px;
    text-align: center;
  }
  .stat-label { font-size: 11px; color: var(--muted); text-transform: uppercase; }
  .stat-val { font-family: 'JetBrains Mono', monospace; font-size: 14px; margin-top: 4px; }
  .error-box {
    display: none;
    background: rgba(194, 60, 42, 0.18);
    border: 1px solid var(--dire);
    color: #ff9c8e;
    padding: 12px;
    border-radius: 5px;
    margin-bottom: 16px;
    text-align: center;
    font-size: 14px;
  }
  .log-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 8px;
  }
  .clear-btn {
    background: transparent;
    border: 1px solid var(--panel-border);
    color: var(--muted);
    padding: 4px 10px;
    font-size: 11px;
    cursor: pointer;
    border-radius: 4px;
  }
  .clear-btn:hover { border-color: var(--dire); color: #ff9c8e; }
  .log-list {
    list-style: none;
    background: #0d1015;
    border: 1px solid var(--panel-border);
    border-radius: 5px;
    padding: 10px 14px;
    max-height: 190px;
    overflow-y: auto;
    font-family: 'JetBrains Mono', monospace;
    font-size: 13px;
  }
  .log-list li {
    padding: 6px 0;
    border-bottom: 1px solid #1a202b;
    color: #cbd5e1;
  }
  .log-list li:last-child { border-bottom: none; }
</style>
</head>
<body>
<div class="container">
  <header>
    <div class="badge">C# Backend · Localhost:5050</div>
    <h1>Калькулятор Дробей</h1>
  </header>

  <div class="runes">
    <button class="rune-btn" onclick="applyPreset(1,2,1,3,'add')">Руна: 1/2 + 1/3</button>
    <button class="rune-btn" onclick="applyPreset(3,4,1,4,'sub')">Руна: 3/4 − 1/4</button>
    <button class="rune-btn" onclick="applyPreset(2,3,3,4,'mul')">Руна: 2/3 × 3/4</button>
    <button class="rune-btn" onclick="applyPreset(1,2,2,3,'div')">Руна: 1/2 ÷ 2/3</button>
    <button class="rune-btn" onclick="applyPreset(7,3,1,1,'mixed')">Руна: 7/3 → Смешанное</button>
    <button class="rune-btn" onclick="applyPreset(10,20,1,1,'simplify')">Руна: 10/20 → Сократить</button>
  </div>

  <div class="grid">
    <div class="card radiant">
      <div class="card-title">Первая дробь (Radiant)</div>
      <div class="frac-box">
        <input id="num1" class="frac-input" type="number" value="1" />
        <div class="frac-bar"></div>
        <input id="den1" class="frac-input" type="number" value="2" />
      </div>
    </div>

    <div id="opSymbol" class="op-badge">+</div>

    <div id="card2" class="card dire">
      <div class="card-title">Вторая дробь (Dire)</div>
      <div class="frac-box">
        <input id="num2" class="frac-input" type="number" value="1" />
        <div class="frac-bar"></div>
        <input id="den2" class="frac-input" type="number" value="3" />
      </div>
    </div>
  </div>

  <div class="skills-section">
    <div class="section-label">Способности (Две дроби)</div>
    <div class="skills-row">
      <button class="skill-btn active" data-op="add" data-sym="+" onclick="selectOp('add','+')">
        <span class="hotkey">Q</span><span class="skill-sym">+</span><span class="skill-name">Сложение</span>
      </button>
      <button class="skill-btn" data-op="sub" data-sym="−" onclick="selectOp('sub','−')">
        <span class="hotkey">W</span><span class="skill-sym">−</span><span class="skill-name">Вычитание</span>
      </button>
      <button class="skill-btn" data-op="mul" data-sym="×" onclick="selectOp('mul','×')">
        <span class="hotkey">E</span><span class="skill-sym">×</span><span class="skill-name">Умножение</span>
      </button>
      <button class="skill-btn" data-op="div" data-sym="÷" onclick="selectOp('div','÷')">
        <span class="hotkey">R</span><span class="skill-sym">÷</span><span class="skill-name">Деление</span>
      </button>
      <button class="skill-btn" data-op="cmp" data-sym="?" onclick="selectOp('cmp','?')">
        <span class="hotkey">D</span><span class="skill-sym">≶</span><span class="skill-name">Сравнение</span>
      </button>
    </div>

    <div class="section-label">Предметы (Для первой дроби)</div>
    <div class="skills-row">
      <button class="skill-btn" data-op="simplify" data-sym="✂" onclick="selectOp('simplify','✂')">
        <span class="skill-sym">a/b</span><span class="skill-name">Сокращение</span>
      </button>
      <button class="skill-btn" data-op="mixed" data-sym="№" onclick="selectOp('mixed','№')">
        <span class="skill-sym">2 ⅓</span><span class="skill-name">Смешанное</span>
      </button>
      <button class="skill-btn" data-op="decimal" data-sym="0.5" onclick="selectOp('decimal','0.5')">
        <span class="skill-sym">0.5</span><span class="skill-name">Десятичная</span>
      </button>
      <button class="skill-btn" data-op="power" data-sym="xⁿ" onclick="selectOp('power','xⁿ')">
        <span class="skill-sym">xⁿ</span><span class="skill-name">Степень</span>
      </button>
      <button class="skill-btn" data-op="reciprocal" data-sym="1/x" onclick="selectOp('reciprocal','1/x')">
        <span class="skill-sym">b/a</span><span class="skill-name">Обратная</span>
      </button>
    </div>
  </div>

  <div id="expBar" class="exp-bar">
    <span>Показатель степени (n):</span>
    <input id="expVal" class="frac-input" style="width:90px;font-size:16px;padding:4px;" type="number" value="2" />
  </div>

  <button class="cast-btn" onclick="calculate()">Применить способность (Enter)</button>

  <div id="errorBox" class="error-box"></div>

  <div class="result-panel">
    <div class="card-title" style="margin-bottom:0;">Результат вычисления C#</div>
    <div id="resultMain" class="result-main">5/6</div>
    <div class="stats-grid">
      <div><div class="stat-label">Смешанное</div><div id="statMixed" class="stat-val">5/6</div></div>
      <div><div class="stat-label">Десятичная</div><div id="statDec" class="stat-val">0.833333</div></div>
      <div><div class="stat-label">Тип дроби</div><div id="statProper" class="stat-val">Правильная</div></div>
    </div>
  </div>

  <div class="log-header">
    <div class="section-label" style="margin:0;">Combat Log (История C#)</div>
    <button class="clear-btn" onclick="clearHistory()">Очистить лог</button>
  </div>
  <ul id="logList" class="log-list">
    <li>Ожидание первого вычисления...</li>
  </ul>
</div>

<script>
  let currentOp = 'add';
  const unaryOps = new Set(['simplify', 'mixed', 'decimal', 'power', 'reciprocal']);

  function selectOp(op, sym) {
    currentOp = op;
    document.getElementById('opSymbol').textContent = sym;
    document.querySelectorAll('.skill-btn').forEach(b => {
      b.classList.toggle('active', b.dataset.op === op);
    });
    document.getElementById('card2').classList.toggle('disabled', unaryOps.has(op));
    document.getElementById('expBar').classList.toggle('visible', op === 'power');
    calculate();
  }

  function applyPreset(n1, d1, n2, d2, op) {
    document.getElementById('num1').value = n1;
    document.getElementById('den1').value = d1;
    document.getElementById('num2').value = n2;
    document.getElementById('den2').value = d2;
    const btn = document.querySelector(`.skill-btn[data-op="${op}"]`);
    selectOp(op, btn ? btn.dataset.sym : '+');
  }

  async function calculate() {
    const errBox = document.getElementById('errorBox');
    errBox.style.display = 'none';

    const payload = {
      op: currentOp,
      num1: parseInt(document.getElementById('num1').value, 10),
      den1: parseInt(document.getElementById('den1').value, 10),
      num2: parseInt(document.getElementById('num2').value, 10),
      den2: parseInt(document.getElementById('den2').value, 10),
      exp: parseInt(document.getElementById('expVal').value, 10) || 0
    };

    if (Number.isNaN(payload.num1) || Number.isNaN(payload.den1) ||
       (!unaryOps.has(currentOp) && (Number.isNaN(payload.num2) || Number.isNaN(payload.den2)))) {
      errBox.textContent = 'Введите корректные целые числа для числителя и знаменателя.';
      errBox.style.display = 'block';
      return;
    }

    try {
      const resp = await fetch('/api/calc', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      const data = await resp.json();
      if (!resp.ok || !data.ok) {
        errBox.textContent = data.error || 'Ошибка вычисления.';
        errBox.style.display = 'block';
        return;
      }

      document.getElementById('resultMain').textContent = data.mainResult;
      document.getElementById('statMixed').textContent = data.mixed;
      document.getElementById('statDec').textContent = data.dec;
      document.getElementById('statProper').textContent = data.proper;

      const list = document.getElementById('logList');
      list.innerHTML = data.history.map(item => `<li>${item}</li>`).join('');
    } catch (e) {
      errBox.textContent = 'Нет соединения с локальным сервером C#.';
      errBox.style.display = 'block';
    }
  }

  async function clearHistory() {
    await fetch('/api/clear', { method: 'POST' });
    document.getElementById('logList').innerHTML = '<li>Лог очищен.</li>';
  }

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') { calculate(); return; }
    if (document.activeElement.tagName === 'INPUT') return;
    const key = e.key.toLowerCase();
    if (key === 'q' || key === 'й') selectOp('add', '+');
    if (key === 'w' || key === 'ц') selectOp('sub', '−');
    if (key === 'e' || key === 'у') selectOp('mul', '×');
    if (key === 'r' || key === 'к') selectOp('div', '÷');
    if (key === 'd' || key === 'в') selectOp('cmp', '?');
  });

  calculate();
</script>
</body>
</html>
""";
}