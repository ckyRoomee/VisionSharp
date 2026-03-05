using System.Text.Json;
using VisionSharp.Dashboard.Models;
using VisionSharp.Dashboard.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<InspectionStore>();

var app = builder.Build();

var store = app.Services.GetRequiredService<InspectionStore>();

// Serve the dashboard HTML
app.MapGet("/", () => Results.Content(DashboardHtml.Content, "text/html"));

// API endpoints
app.MapGet("/api/stats", (InspectionStore s) => s.GetStats());

app.MapGet("/api/records", (InspectionStore s, int? count) => s.GetRecent(count ?? 50));

app.MapPost("/api/records", async (HttpRequest request, InspectionStore s) =>
{
    var record = await JsonSerializer.DeserializeAsync<InspectionRecord>(
        request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    if (record == null) return Results.BadRequest("Invalid record");
    s.Add(record);
    return Results.Ok(new { id = record.Id });
});

// Seed demo data for testing
app.MapPost("/api/demo-seed", (InspectionStore s) =>
{
    var rng = new Random(42);
    var labels = new[] { "scratch", "dent", "stain", "crack", "missing" };

    for (var i = 0; i < 200; i++)
    {
        var isPass = rng.NextDouble() > 0.15; // ~85% yield
        var defects = new List<DefectRecord>();
        if (!isPass)
        {
            var defectCount = rng.Next(1, 4);
            for (var d = 0; d < defectCount; d++)
            {
                defects.Add(new DefectRecord
                {
                    X = rng.Next(0, 500), Y = rng.Next(0, 500),
                    Width = rng.Next(5, 50), Height = rng.Next(5, 50),
                    Score = rng.NextDouble(), Label = labels[rng.Next(labels.Length)]
                });
            }
        }

        s.Add(new InspectionRecord
        {
            Timestamp = DateTime.UtcNow.AddMinutes(-rng.Next(0, 1440)),
            IsPass = isPass,
            TotalElapsedMs = 10 + rng.NextDouble() * 40,
            DefectCount = defects.Count,
            Defects = defects,
            Operators =
            [
                new() { Name = "BrightnessCheck", IsPass = true, ElapsedMs = 1 + rng.NextDouble() * 3 },
                new() { Name = "Threshold", IsPass = true, ElapsedMs = 0.5 + rng.NextDouble() * 2 },
                new() { Name = "BlobDetector", IsPass = isPass, ElapsedMs = 2 + rng.NextDouble() * 5 },
            ]
        });
    }

    return Results.Ok(new { seeded = 200 });
});

app.Run();

static class DashboardHtml
{
    public const string Content = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>VisionSharp Dashboard</title>
<style>
  * { margin: 0; padding: 0; box-sizing: border-box; }
  body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #0f172a; color: #e2e8f0; }
  .header { background: #1e293b; padding: 16px 24px; border-bottom: 1px solid #334155; display: flex; align-items: center; justify-content: space-between; }
  .header h1 { font-size: 20px; font-weight: 600; }
  .header .badge { background: #22c55e; color: #000; padding: 4px 12px; border-radius: 12px; font-size: 12px; font-weight: 600; }
  .container { max-width: 1400px; margin: 0 auto; padding: 24px; }
  .grid { display: grid; grid-template-columns: repeat(4, 1fr); gap: 16px; margin-bottom: 24px; }
  .card { background: #1e293b; border-radius: 12px; padding: 20px; border: 1px solid #334155; }
  .card-title { font-size: 12px; text-transform: uppercase; color: #94a3b8; margin-bottom: 8px; letter-spacing: 0.5px; }
  .card-value { font-size: 32px; font-weight: 700; }
  .card-sub { font-size: 13px; color: #64748b; margin-top: 4px; }
  .pass { color: #22c55e; }
  .fail { color: #ef4444; }
  .neutral { color: #3b82f6; }
  .grid-2 { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin-bottom: 24px; }
  .chart-card { background: #1e293b; border-radius: 12px; padding: 20px; border: 1px solid #334155; }
  .chart-card h3 { font-size: 14px; margin-bottom: 16px; color: #cbd5e1; }
  .bar-chart { display: flex; flex-direction: column; gap: 8px; }
  .bar-row { display: flex; align-items: center; gap: 10px; }
  .bar-label { width: 80px; font-size: 12px; color: #94a3b8; text-align: right; }
  .bar-track { flex: 1; height: 24px; background: #0f172a; border-radius: 4px; overflow: hidden; }
  .bar-fill { height: 100%; border-radius: 4px; display: flex; align-items: center; padding-left: 8px; font-size: 11px; font-weight: 600; min-width: 30px; transition: width 0.5s; }
  .bar-count { width: 40px; font-size: 12px; color: #64748b; text-align: right; }
  .trend-chart { display: flex; align-items: flex-end; gap: 4px; height: 160px; padding-top: 8px; }
  .trend-bar { flex: 1; display: flex; flex-direction: column; align-items: center; gap: 4px; }
  .trend-bar-inner { width: 100%; border-radius: 3px 3px 0 0; transition: height 0.5s; min-height: 2px; }
  .trend-label { font-size: 9px; color: #64748b; writing-mode: vertical-rl; transform: rotate(180deg); max-height: 50px; overflow: hidden; }
  table { width: 100%; border-collapse: collapse; }
  th, td { padding: 10px 14px; text-align: left; font-size: 13px; }
  th { color: #94a3b8; font-weight: 500; border-bottom: 1px solid #334155; }
  td { border-bottom: 1px solid #1e293b; }
  tr:hover td { background: #1e293b; }
  .status { padding: 3px 10px; border-radius: 10px; font-size: 11px; font-weight: 600; }
  .status-pass { background: #052e16; color: #22c55e; }
  .status-fail { background: #450a0a; color: #ef4444; }
  .btn { background: #3b82f6; color: white; border: none; padding: 8px 16px; border-radius: 6px; cursor: pointer; font-size: 13px; }
  .btn:hover { background: #2563eb; }
  .actions { display: flex; gap: 8px; align-items: center; }
  #loading { text-align: center; padding: 40px; color: #64748b; }
</style>
</head>
<body>
<div class="header">
  <h1>VisionSharp Dashboard</h1>
  <div class="actions">
    <button class="btn" onclick="seedDemo()">Load Demo Data</button>
    <button class="btn" onclick="refresh()">Refresh</button>
    <span class="badge" id="status-badge">LIVE</span>
  </div>
</div>
<div class="container">
  <div class="grid" id="kpi-cards">
    <div class="card"><div class="card-title">Total Inspections</div><div class="card-value neutral" id="kpi-total">--</div></div>
    <div class="card"><div class="card-title">Yield Rate</div><div class="card-value pass" id="kpi-yield">--</div><div class="card-sub" id="kpi-pf">--</div></div>
    <div class="card"><div class="card-title">Defects Found</div><div class="card-value fail" id="kpi-defects">--</div></div>
    <div class="card"><div class="card-title">Avg Cycle Time</div><div class="card-value neutral" id="kpi-cycle">--</div></div>
  </div>

  <div class="grid-2">
    <div class="chart-card">
      <h3>Defect Distribution</h3>
      <div class="bar-chart" id="defect-chart"></div>
    </div>
    <div class="chart-card">
      <h3>Hourly Yield Trend</h3>
      <div class="trend-chart" id="trend-chart"></div>
    </div>
  </div>

  <div class="chart-card">
    <h3>Recent Inspections</h3>
    <table>
      <thead><tr><th>ID</th><th>Time</th><th>Status</th><th>Cycle Time</th><th>Defects</th><th>Operators</th></tr></thead>
      <tbody id="records-table"></tbody>
    </table>
  </div>
</div>

<script>
const colors = ['#3b82f6','#ef4444','#f59e0b','#22c55e','#8b5cf6','#ec4899','#06b6d4','#f97316'];

async function refresh() {
  try {
    const [statsRes, recordsRes] = await Promise.all([
      fetch('/api/stats'), fetch('/api/records?count=30')
    ]);
    const stats = await statsRes.json();
    const records = await recordsRes.json();
    renderKPIs(stats);
    renderDefectChart(stats.defectDistribution);
    renderTrend(stats.hourlyTrend);
    renderRecords(records);
  } catch(e) { console.error(e); }
}

function renderKPIs(s) {
  document.getElementById('kpi-total').textContent = s.totalInspections.toLocaleString();
  document.getElementById('kpi-yield').textContent = s.yieldRate.toFixed(1) + '%';
  document.getElementById('kpi-pf').textContent = `${s.passCount} pass / ${s.failCount} fail`;
  document.getElementById('kpi-defects').textContent = Object.values(s.defectDistribution).reduce((a,b)=>a+b, 0).toLocaleString();
  document.getElementById('kpi-cycle').textContent = s.avgCycleTimeMs.toFixed(1) + 'ms';
}

function renderDefectChart(dist) {
  const el = document.getElementById('defect-chart');
  const entries = Object.entries(dist).sort((a,b) => b[1]-a[1]);
  const max = entries.length > 0 ? entries[0][1] : 1;
  el.innerHTML = entries.map(([label, count], i) => `
    <div class="bar-row">
      <div class="bar-label">${label}</div>
      <div class="bar-track"><div class="bar-fill" style="width:${Math.max(count/max*100,5)}%;background:${colors[i%colors.length]}">${count}</div></div>
    </div>`).join('') || '<div style="color:#64748b;padding:20px">No defects recorded</div>';
}

function renderTrend(trend) {
  const el = document.getElementById('trend-chart');
  if(!trend.length) { el.innerHTML='<div style="color:#64748b">No data</div>'; return; }
  const maxTotal = Math.max(...trend.map(t=>t.total), 1);
  el.innerHTML = trend.map(t => {
    const h = Math.max(t.total / maxTotal * 140, 4);
    const color = t.yieldRate >= 90 ? '#22c55e' : t.yieldRate >= 70 ? '#f59e0b' : '#ef4444';
    return `<div class="trend-bar"><div class="trend-bar-inner" style="height:${h}px;background:${color}" title="${t.hour}: ${t.yieldRate.toFixed(1)}% (${t.total})"></div><div class="trend-label">${t.hour.slice(11,16)||t.hour.slice(-5)}</div></div>`;
  }).join('');
}

function renderRecords(records) {
  const el = document.getElementById('records-table');
  el.innerHTML = records.map(r => `<tr>
    <td style="font-family:monospace;font-size:12px">${r.id}</td>
    <td>${new Date(r.timestamp).toLocaleTimeString()}</td>
    <td><span class="status ${r.isPass?'status-pass':'status-fail'}">${r.isPass?'PASS':'FAIL'}</span></td>
    <td>${r.totalElapsedMs.toFixed(1)}ms</td>
    <td>${r.defectCount}</td>
    <td>${(r.operators||[]).map(o=>`<span style="color:${o.isPass?'#22c55e':'#ef4444'}">${o.name}</span>`).join(' &rarr; ')}</td>
  </tr>`).join('');
}

async function seedDemo() {
  await fetch('/api/demo-seed', {method:'POST'});
  refresh();
}

refresh();
setInterval(refresh, 5000);
</script>
</body>
</html>
""";
}
