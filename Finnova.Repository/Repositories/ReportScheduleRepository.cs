using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Repository.Repositories;

public class ReportScheduleRepository(FinnovaDbContext db) : IReportScheduleRepository
{
    public Task<ReportSchedule?> GetAsync(Guid id, CancellationToken ct) =>
        db.ReportSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        var trimmed = name.Trim();
        return db.ReportSchedules.AsNoTracking()
            .AnyAsync(x => x.Name == trimmed && (excludeId == null || x.Id != excludeId), ct);
    }

    public void Add(ReportSchedule schedule) => db.ReportSchedules.Add(schedule);

    public async Task<(List<ReportSchedule> Items, int Total)> SearchAsync(int page, int pageSize, CancellationToken ct)
    {
        var q = db.ReportSchedules.AsNoTracking();
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(x => x.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<ReportSchedule>> GetDueAsync(DateTime nowUtc, int limit, CancellationToken ct) =>
        db.ReportSchedules.Where(x => x.IsActive && x.NextRunUtc != null && x.NextRunUtc <= nowUtc)
            .OrderBy(x => x.NextRunUtc).Take(limit).ToListAsync(ct);

    public async Task<bool> TryAddRunAsync(ReportScheduleRun run, CancellationToken ct)
    {
        db.ReportScheduleRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(run).State = EntityState.Detached;   // another instance holds this occurrence
            return false;
        }
    }

    public async Task<(List<ReportScheduleRun> Items, int Total)> SearchRunsAsync(
        Guid scheduleId, int page, int pageSize, CancellationToken ct)
    {
        var q = db.ReportScheduleRuns.AsNoTracking().Where(x => x.ScheduleId == scheduleId);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.StartedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public void AddRunFiles(IEnumerable<ReportScheduleRunFile> files) => db.ReportScheduleRunFiles.AddRange(files);

    public async Task<IReadOnlyDictionary<Guid, List<ReportRunFileInfo>>> GetRunFileInfosAsync(
        IReadOnlyCollection<Guid> runIds, CancellationToken ct)
    {
        var rows = await db.ReportScheduleRunFiles.AsNoTracking().Where(f => runIds.Contains(f.RunId))
            .Select(f => new { f.RunId, f.Format, f.FileName, f.SizeBytes }).ToListAsync(ct);
        return rows.GroupBy(r => r.RunId).ToDictionary(g => g.Key,
            g => g.OrderBy(r => r.Format).Select(r => new ReportRunFileInfo(r.Format.ToString(), r.FileName, r.SizeBytes)).ToList());
    }

    public Task<ReportScheduleRunFile?> GetRunFileAsync(Guid scheduleId, Guid runId, ReportFormats format, CancellationToken ct) =>
        db.ReportScheduleRunFiles.AsNoTracking().FirstOrDefaultAsync(f => f.RunId == runId && f.Format == format
            && db.ReportScheduleRuns.Any(r => r.Id == runId && r.ScheduleId == scheduleId), ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
