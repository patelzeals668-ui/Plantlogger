using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PlantLogger.Application.DTOs;
using PlantLogger.Application.Interfaces;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;

namespace PlantLogger.Infrastructure.Persistence.Repositories;

public sealed class PlcConfigurationRepository : IPlcConfigurationRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;

    public PlcConfigurationRepository(IDbContextFactory<PlantLoggerDbContext> factory) => _factory = factory;

    public async Task<PlcConfiguration?> GetActiveAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.PlcConfigurations.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive, ct);
    }

    public async Task<PlcConfiguration?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.PlcConfigurations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<PlcConfiguration> UpsertAsync(PlcConfiguration entity, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var existing = await db.PlcConfigurations.FirstOrDefaultAsync(x => x.Id == entity.Id, ct);
        if (existing is null)
        {
            // Deactivate others
            var others = await db.PlcConfigurations.Where(x => x.IsActive).ToListAsync(ct);
            foreach (var o in others) o.IsActive = false;
            db.PlcConfigurations.Add(entity);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(entity);
        }
        await db.SaveChangesAsync(ct);
        return entity;
    }
}

public sealed class RegisterMappingRepository : IRegisterMappingRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;

    public RegisterMappingRepository(IDbContextFactory<PlantLoggerDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<PlcRegisterMapping>> GetByPlcAsync(Guid plcId, bool enabledOnly = false, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var q = db.PlcRegisterMappings.AsNoTracking()
            .Include(m => m.Parameter)
            .Where(m => m.PlcId == plcId);
        if (enabledOnly) q = q.Where(m => m.IsEnabled);
        return await q.OrderBy(m => m.Parameter!.SortOrder).ToListAsync(ct);
    }

    public async Task<PlcRegisterMapping?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.PlcRegisterMappings.AsNoTracking().Include(m => m.Parameter).FirstOrDefaultAsync(m => m.Id == id, ct);
    }

    public async Task<PlcRegisterMapping> UpsertAsync(PlcRegisterMapping mapping, PlcParameter parameter, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);

        var existingParam = await db.PlcParameters.FirstOrDefaultAsync(p => p.Id == parameter.Id, ct);
        if (existingParam is null)
            db.PlcParameters.Add(parameter);
        else
            db.Entry(existingParam).CurrentValues.SetValues(parameter);

        var existing = await db.PlcRegisterMappings.FirstOrDefaultAsync(m => m.Id == mapping.Id, ct);
        if (existing is null)
        {
            if (mapping.Id == Guid.Empty) mapping.Id = Guid.NewGuid();
            db.PlcRegisterMappings.Add(mapping);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(mapping);
        }

        await db.SaveChangesAsync(ct);
        mapping.Parameter = parameter;
        return mapping;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var mapping = await db.PlcRegisterMappings.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (mapping is null) return;
        var paramId = mapping.ParameterId;
        db.PlcRegisterMappings.Remove(mapping);
        var param = await db.PlcParameters.FirstOrDefaultAsync(p => p.Id == paramId, ct);
        if (param is not null && !await db.ProcessReadings.AnyAsync(r => r.ParameterId == paramId, ct))
            db.PlcParameters.Remove(param);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetEnabledAsync(Guid id, bool enabled, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var mapping = await db.PlcRegisterMappings.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (mapping is null) return;
        mapping.IsEnabled = enabled;
        mapping.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkVerifiedAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var mapping = await db.PlcRegisterMappings.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (mapping is null) return;
        mapping.HardwareVerified = true;
        mapping.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}

public sealed class ProcessReadingRepository : IProcessReadingRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;
    private readonly Func<string> _connectionString;

    public ProcessReadingRepository(IDbContextFactory<PlantLoggerDbContext> factory, Func<string> connectionString)
    {
        _factory = factory;
        _connectionString = connectionString;
    }

    public async Task InsertBatchAsync(IEnumerable<ProcessReading> readings, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var batch = readings.ToList();
        if (batch.Count == 0) return;

        var batchIds = batch.Select(reading => reading.CollectionBatchId).Distinct().ToArray();
        var existing = await db.ProcessReadings.AsNoTracking()
            .Where(reading => batchIds.Contains(reading.CollectionBatchId))
            .Select(reading => new
            {
                reading.PlcId,
                reading.ParameterId,
                reading.RecordTimeUtc,
                reading.CollectionBatchId
            })
            .ToListAsync(ct);
        var existingKeys = existing
            .Select(reading => (reading.PlcId, reading.ParameterId, reading.RecordTimeUtc, reading.CollectionBatchId))
            .ToHashSet();
        db.ProcessReadings.AddRange(batch.Where(reading =>
            !existingKeys.Contains((reading.PlcId, reading.ParameterId, reading.RecordTimeUtc, reading.CollectionBatchId))));
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProcessReading>> GetLatestPerParameterAsync(Guid plcId, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var latest = await db.ProcessReadings.AsNoTracking()
            .Where(r => r.PlcId == plcId)
            .GroupBy(r => r.ParameterId)
            .Select(g => g.OrderByDescending(x => x.RecordTimeUtc).First())
            .ToListAsync(ct);
        return latest;
    }

    public async Task<IReadOnlyList<ProcessReading>> GetTrendAsync(Guid plcId, Guid parameterId, DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.ProcessReadings.AsNoTracking()
            .Where(r => r.PlcId == plcId && r.ParameterId == parameterId && r.RecordTimeUtc >= fromUtc && r.RecordTimeUtc <= toUtc)
            .OrderBy(r => r.RecordTimeUtc)
            .Take(2000)
            .ToListAsync(ct);
    }

    public async Task<HistoricalQueryResultDto> QueryHistoricalAsync(HistoricalQueryRequest request, CancellationToken ct = default)
    {
        var cs = _connectionString();
        await using var conn = new SqlConnection(cs);
        await conn.OpenAsync(ct);

        var filters = new List<string>
        {
            "RecordTimeUtc >= @FromUtc",
            "RecordTimeUtc <= @ToUtc"
        };
        var parameters = new DynamicParameters(new
        {
            request.FromUtc,
            request.ToUtc,
            request.PlcId,
            Quality = request.Quality.HasValue ? (int?)request.Quality.Value : null
        });
        if (request.PlcId.HasValue)
            filters.Add("PlcId = @PlcId");
        if (request.Quality.HasValue)
            filters.Add("Quality = @Quality");
        if (request.ParameterIds is { Count: > 0 })
        {
            filters.Add("ParameterId IN @ParameterIds");
            parameters.Add("ParameterIds", request.ParameterIds);
        }

        var whereSql = string.Join(" AND ", filters);
        var countSql = $"""
            SELECT COUNT(DISTINCT CollectionBatchId)
            FROM ProcessReadings
            WHERE {whereSql}
            """;

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: ct));

        var offset = (request.Page - 1) * request.PageSize;
        var sortDirection = request.SortDescending ? "DESC" : "ASC";
        var batchSql = $"""
            SELECT CollectionBatchId, MIN(RecordTimeUtc) AS RecordTimeUtc
            FROM ProcessReadings
            WHERE {whereSql}
            GROUP BY CollectionBatchId
            ORDER BY MIN(RecordTimeUtc) {sortDirection}
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
            """;

        parameters.Add("Offset", offset);
        parameters.Add("PageSize", request.PageSize);
        var batches = (await conn.QueryAsync<(Guid CollectionBatchId, DateTime RecordTimeUtc)>(
            new CommandDefinition(batchSql, parameters, cancellationToken: ct))).ToList();

        if (batches.Count == 0)
            return new HistoricalQueryResultDto(Array.Empty<HistoricalRowDto>(), total, request.Page, request.PageSize);

        var batchIds = batches.Select(b => b.CollectionBatchId).ToArray();

        var detailFilter = request.ParameterIds is { Count: > 0 }
            ? "AND r.ParameterId IN @ParameterIds"
            : string.Empty;
        var detailSql = $"""
            SELECT r.CollectionBatchId, r.RecordTimeUtc, r.NumericValue, r.Quality, p.Name AS ParameterName
            FROM ProcessReadings r
            INNER JOIN PLCParameters p ON p.Id = r.ParameterId
            WHERE r.CollectionBatchId IN @BatchIds
              {detailFilter}
            """;

        var details = (await conn.QueryAsync(new CommandDefinition(detailSql, new
        {
            BatchIds = batchIds,
            ParameterIds = request.ParameterIds
        }, cancellationToken: ct))).ToList();

        var rows = batches.Select(b =>
        {
            var items = details.Where(d => (Guid)d.CollectionBatchId == b.CollectionBatchId).ToList();
            var values = new Dictionary<string, decimal?>();
            var qualities = new Dictionary<string, ReadingQuality>();
            foreach (var item in items)
            {
                string name = item.ParameterName;
                values[name] = (decimal?)item.NumericValue;
                qualities[name] = (ReadingQuality)(int)item.Quality;
            }
            return new HistoricalRowDto(b.RecordTimeUtc, b.CollectionBatchId, values, qualities);
        }).ToList();

        return new HistoricalQueryResultDto(rows, total, request.Page, request.PageSize);
    }

    public async Task<IReadOnlyList<ProcessReading>> GetForExportAsync(DateTime fromUtc, DateTime toUtc, Guid? plcId, IReadOnlyList<Guid>? parameterIds, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var q = db.ProcessReadings.AsNoTracking()
            .Include(r => r.Parameter)
            .Where(r => r.RecordTimeUtc >= fromUtc && r.RecordTimeUtc <= toUtc);
        if (plcId.HasValue) q = q.Where(r => r.PlcId == plcId);
        if (parameterIds is { Count: > 0 }) q = q.Where(r => parameterIds.Contains(r.ParameterId));
        return await q.OrderBy(r => r.RecordTimeUtc).Take(100_000).ToListAsync(ct);
    }
}

public sealed class PendingReadingRepository : IPendingReadingRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;
    public PendingReadingRepository(IDbContextFactory<PlantLoggerDbContext> factory) => _factory = factory;

    public async Task EnqueueAsync(IEnumerable<PendingReading> readings, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        db.PendingReadings.AddRange(readings);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PendingReading>> DequeueBatchAsync(int maxCount, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.PendingReadings.OrderBy(p => p.CreatedAtUtc).Take(maxCount).ToListAsync(ct);
    }

    public async Task DeleteAsync(IEnumerable<long> ids, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var list = ids.ToList();
        await db.PendingReadings.Where(p => list.Contains(p.Id)).ExecuteDeleteAsync(ct);
    }

    public async Task IncrementRetryAsync(IEnumerable<long> ids, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var list = ids.ToList();
        var items = await db.PendingReadings.Where(p => list.Contains(p.Id)).ToListAsync(ct);
        foreach (var item in items)
        {
            item.RetryCount++;
            item.LastRetryUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }
}

public sealed class ApplicationLogRepository : IApplicationLogRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;
    public ApplicationLogRepository(IDbContextFactory<PlantLoggerDbContext> factory) => _factory = factory;

    public async Task AddAsync(ApplicationLog log, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        db.ApplicationLogs.Add(log);
        await db.SaveChangesAsync(ct);
    }

    public async Task<LogQueryResultDto> QueryAsync(LogQueryRequest request, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var q = db.ApplicationLogs.AsNoTracking().AsQueryable();
        if (request.FromUtc.HasValue) q = q.Where(l => l.TimestampUtc >= request.FromUtc);
        if (request.ToUtc.HasValue) q = q.Where(l => l.TimestampUtc <= request.ToUtc);
        if (!string.IsNullOrWhiteSpace(request.Level)) q = q.Where(l => l.Level == request.Level);
        if (request.Category.HasValue) q = q.Where(l => l.Category == request.Category);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(l => l.TimestampUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new LogQueryResultDto(
            items.Select(l => new ActivityItemDto(l.TimestampUtc, l.Level, l.Category.ToString(), l.EventType, l.Message)).ToList(),
            total);
    }

    public async Task<IReadOnlyList<ApplicationLog>> GetRecentAsync(int count, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.ApplicationLogs.AsNoTracking().OrderByDescending(l => l.TimestampUtc).Take(count).ToListAsync(ct);
    }
}

public sealed class SettingsRepository : ISettingsRepository
{
    private readonly IDbContextFactory<PlantLoggerDbContext> _factory;
    public SettingsRepository(IDbContextFactory<PlantLoggerDbContext> factory) => _factory = factory;

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.ApplicationSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
    }

    public async Task SetAsync(string key, string value, string? description = null, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var existing = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = value, Description = description });
        else
        {
            existing.Value = value;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            if (description is not null) existing.Description = description;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        return await db.ApplicationSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
    }
}
