using System.Globalization;
using CARMS.Api.Dtos;
using CARMS.Core.Enums;
using CARMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Services;

/// <summary>
/// Computes reports and dashboard aggregations from per-child apprehension records.
/// Cell semantics: one child-apprehension instance (each catch counts).
/// Age: derived from birthdate (age at apprehension) when known, otherwise the
/// child's stored fallback bracket; children with neither birthdate nor bracket
/// are counted in the "(age not recorded)" bucket.
/// </summary>
public class ReportService(CARMSDbContext db)
{
    public const string UnknownAgeLabel = "(age not recorded)";

    public static (DateTime Start, DateTime End) QuarterRange(int year, int quarter)
    {
        var start = new DateTime(year, (quarter - 1) * 3 + 1, 1);
        return (start, start.AddMonths(3).AddSeconds(-1));
    }

    public static (DateTime Start, DateTime End) YearRange(int year) =>
        (new DateTime(year, 1, 1), new DateTime(year, 12, 31, 23, 59, 59));

    public static string QuarterLabel(int year, int quarter)
    {
        var (start, _) = QuarterRange(year, quarter);
        var monthNames = Enumerable.Range(0, 3)
            .Select(i => start.AddMonths(i).ToString("MMMM", CultureInfo.InvariantCulture))
            .ToArray();
        return $"{monthNames[0]} - {monthNames[2]} {year}";
    }

    private static int AgeAt(DateOnly birth, DateTime on) =>
        on.Year - birth.Year - (on.Date < new DateTime(birth.Year, birth.Month, birth.Day) ? 1 : 0);

    /// <summary>Bracket index from birthdate (preferred) or stored fallback bracket. -1 = age not recorded.</summary>
    private static int BracketIndex(DateTime occurredAt, DateOnly? birth, int? bracketSortOrder)
    {
        if (birth is not null)
        {
            var age = AgeAt(birth.Value, occurredAt);
            return age switch
            {
                <= 5 => 0,
                <= 8 => 1,
                <= 11 => 2,
                <= 15 => 3,
                <= 17 => 4,
                _ => 5
            };
        }
        return bracketSortOrder is null ? -1 : bracketSortOrder.Value - 1;
    }

    private sealed record InstanceRow(
        int BarangayId,
        DateTime OccurredAt,
        string Sex,
        DateOnly? BirthDate,
        int? BracketOrder,
        string? HomeLgu,
        bool IsNonResident,
        int? LocationId);

    private async Task<List<InstanceRow>> InstancesAsync(DateTime start, DateTime end) =>
        await (
            from ac in db.ApprehensionChildren.AsNoTracking()
            join a in db.Apprehensions on ac.ApprehensionId equals a.Id
            join c in db.Children on ac.ChildId equals c.Id
            join ab in db.AgeBrackets on c.AgeBracketId equals ab.Id into ageJoin
            from ab in ageJoin.DefaultIfEmpty()
            join rl in db.ResidenceLgus on c.ResidenceLguId equals rl.Id into lguJoin
            from rl in lguJoin.DefaultIfEmpty()
            where a.OccurredAt >= start && a.OccurredAt <= end
            select new
            {
                a.BarangayId,
                a.OccurredAt,
                c.Sex,
                c.BirthDate,
                BracketOrder = (int?)ab.SortOrder,
                HomeLgu = rl != null ? rl.Name : null,
                IsNonResident = rl != null && !rl.IsLocal,
                a.LocationId
            }).ToListAsync()
            is var raw
                ? raw.Select(r => new InstanceRow(
                    r.BarangayId, r.OccurredAt, r.Sex, r.BirthDate,
                    r.BracketOrder, r.HomeLgu, r.IsNonResident, r.LocationId)).ToList()
                : new List<InstanceRow>();

    private static ReportCell Add(ReportCell a, ReportCell b) => new(a.Male + b.Male, a.Female + b.Female);

    private static ReportCell[] RowTotal(ReportCell[][] cells, int buckets)
    {
        var total = new ReportCell[buckets];
        for (var b = 0; b < buckets; b++)
        {
            int m = 0, f = 0;
            for (var mo = 0; mo < cells.Length; mo++)
            {
                m += cells[mo][b].Male;
                f += cells[mo][b].Female;
            }
            total[b] = new ReportCell(m, f);
        }
        return total;
    }

    /// <summary>Flat, one-row-per-child-caught export for the Excel "Records" sheet.</summary>
    public async Task<IReadOnlyList<Dtos.CarRecordRow>> RecordsAsync(int year, int quarter)
    {
        var (start, end) = QuarterRange(year, quarter);
        var bracketLabels = await db.AgeBrackets.AsNoTracking()
            .Where(b => b.IsActive).OrderBy(b => b.SortOrder)
            .Select(b => b.Label).ToListAsync();

        var rows = await (
            from ac in db.ApprehensionChildren.AsNoTracking()
            join a in db.Apprehensions on ac.ApprehensionId equals a.Id
            join c in db.Children on ac.ChildId equals c.Id
            join b in db.Barangays on a.BarangayId equals b.Id
            join ab in db.AgeBrackets on c.AgeBracketId equals ab.Id into ageJoin
            from ab in ageJoin.DefaultIfEmpty()
            join rl in db.ResidenceLgus on c.ResidenceLguId equals rl.Id into lguJoin
            from rl in lguJoin.DefaultIfEmpty()
            join d in db.Dispositions on ac.DispositionId equals d.Id into disJoin
            from d in disJoin.DefaultIfEmpty()
            join l in db.Locations on a.LocationId equals l.Id into locJoin
            from l in locJoin.DefaultIfEmpty()
            join u in db.ApprehendingUnits on a.ApprehendingUnitId equals u.Id into unitJoin
            from u in unitJoin.DefaultIfEmpty()
            where a.OccurredAt >= start && a.OccurredAt <= end
            orderby a.OccurredAt
            select new
            {
                a.OccurredAt,
                Barangay = b.Name,
                Location = l != null ? l.Name : null,
                Unit = u != null ? u.Label : null,
                ChildName = c.LastName + ", " + c.FirstName,
                c.Sex,
                c.BirthDate,
                c.AgeBracketId,
                BracketOrder = (int?)ab.SortOrder,
                Disposition = d != null ? d.Label : null,
                ResidenceLgu = rl != null ? rl.Name : null,
                rl.IsLocal
            }).ToListAsync();

        return rows.Select(r =>
        {
            var age = r.BirthDate is null ? (int?)null : AgeAt(r.BirthDate.Value, r.OccurredAt);
            var idx = BracketIndex(r.OccurredAt, r.BirthDate, r.BracketOrder);
            var bracketLabel = idx >= 0 ? bracketLabels[idx] : UnknownAgeLabel;
            return new Dtos.CarRecordRow(
                r.OccurredAt,
                r.OccurredAt.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                r.Barangay,
                r.Location,
                r.Unit,
                r.ChildName,
                r.Sex,
                age,
                bracketLabel,
                r.Disposition,
                r.ResidenceLgu,
                !r.IsLocal);
        }).ToList();
    }

    public async Task<CarMatrixReport> CarCasesAsync(int year, int quarter)
    {
        var (start, end) = QuarterRange(year, quarter);
        const int mCount = 3;
        var bCount = 6;                              // 6 brackets incl "18 and above"
        var bucketCount = bCount + 1;                // + "(age not recorded)" bucket

        var bracketLabels = await db.AgeBrackets.AsNoTracking()
            .Where(b => b.IsActive).OrderBy(b => b.SortOrder)
            .Select(b => b.Label).ToListAsync();
        bracketLabels.Add(UnknownAgeLabel);

        var barangays = await db.Barangays.AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new { b.Id, b.Name }).ToListAsync();

        var instances = await InstancesAsync(start, end);

        var monthNames = Enumerable.Range(0, mCount)
            .Select(i => start.AddMonths(i).ToString("MMMM", CultureInfo.InvariantCulture))
            .ToArray();

        static ReportCell[][] NewCells(int months, int buckets) =>
            Enumerable.Range(0, months).Select(_ =>
                Enumerable.Range(0, buckets).Select(_ => new ReportCell(0, 0)).ToArray()).ToArray();

        var perBarangay = barangays.ToDictionary(b => b.Id, _ => NewCells(mCount, bucketCount));
        var totalCells = NewCells(mCount, bucketCount);
        var unknownAge = 0;
        var nonResidents = new SortedDictionary<string, int>();

        foreach (var r in instances)
        {
            var monthIdx = (r.OccurredAt.Year - start.Year) * 12 + r.OccurredAt.Month - start.Month;
            if (monthIdx < 0 || monthIdx >= mCount) continue;

            var bracketIdx = BracketIndex(r.OccurredAt, r.BirthDate, r.BracketOrder);
            var bucket = bracketIdx >= 0 ? bracketIdx : bCount;
            if (bracketIdx < 0) unknownAge++;

            var cell = new ReportCell(r.Sex == "Male" ? 1 : 0, r.Sex == "Male" ? 0 : 1);
            if (perBarangay.TryGetValue(r.BarangayId, out var cells))
            {
                cells[monthIdx][bucket] = Add(cells[monthIdx][bucket], cell);
                totalCells[monthIdx][bucket] = Add(totalCells[monthIdx][bucket], cell);
            }

            if (r.IsNonResident && r.HomeLgu is not null)
                nonResidents[r.HomeLgu] = nonResidents.GetValueOrDefault(r.HomeLgu) + 1;
        }

        var matrixRows = barangays.Select(b => new CarMatrixRow(
            b.Name, perBarangay[b.Id], RowTotal(perBarangay[b.Id], bucketCount))).ToList();

        var totalRow = new CarMatrixRow("TOTAL", totalCells, RowTotal(totalCells, bucketCount));

        return new CarMatrixReport(
            year, quarter, QuarterLabel(year, quarter),
            monthNames, bracketLabels, matrixRows, totalRow,
            unknownAge, nonResidents);
    }

    public async Task<CurfewReport> CurfewAsync(int year, int quarter)
    {
        var (start, end) = QuarterRange(year, quarter);
        var instances = await InstancesAsync(start, end);

        var locations = await db.Locations.AsNoTracking()
            .Include(l => l.Barangay)
            .Where(l => l.IsActive)
            .OrderBy(l => l.Barangay!.Name).ThenBy(l => l.Name)
            .Select(l => new { l.Id, Barangay = l.Barangay!.Name, l.Name })
            .ToListAsync();

        var countByLocation = instances
            .Where(i => i.LocationId is not null)
            .GroupBy(i => i.LocationId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var nonResidents = instances
            .Where(i => i.IsNonResident && i.HomeLgu is not null)
            .GroupBy(i => i.HomeLgu!)
            .ToDictionary(g => g.Key, g => g.Count());

        var locationRows = locations
            .Select(l => new LocationCountRow(l.Barangay, l.Name, countByLocation.GetValueOrDefault(l.Id)))
            .ToList();
        var withoutLocation = instances.Count(i => i.LocationId is null);
        if (withoutLocation > 0)
            locationRows.Add(new LocationCountRow("(none)", "No location recorded", withoutLocation));

        return new CurfewReport(
            year, quarter, QuarterLabel(year, quarter),
            DateTime.Now.ToString("MMM. d, yyyy", CultureInfo.InvariantCulture),
            locationRows,
            instances.Count,
            nonResidents);
    }

    public async Task<YearOverview> OverviewAsync(int year)
    {
        var (start, end) = YearRange(year);
        var instances = await InstancesAsync(start, end);

        var totalChildren = await db.Children.CountAsync();
        var openCases = await db.CarCases.AsNoTracking()
            .CountAsync(c => c.Status == CarCaseStatus.Open || c.Status == CarCaseStatus.Monitoring);

        var monthNames = Enumerable.Range(0, 12)
            .Select(i => new DateTime(year, i + 1, 1).ToString("MMM", CultureInfo.InvariantCulture))
            .ToArray();
        var perMonth = monthNames.Select(m => new MonthCount(m, 0)).ToArray();
        foreach (var i in instances)
        {
            if (i.OccurredAt.Year == year)
                perMonth[i.OccurredAt.Month - 1] = perMonth[i.OccurredAt.Month - 1] with
                {
                    Caught = perMonth[i.OccurredAt.Month - 1].Caught + 1
                };
        }

        var barangayNames = await db.Barangays.AsNoTracking()
            .Select(b => new { b.Id, b.Name }).ToDictionaryAsync(b => b.Id, b => b.Name);
        var perBarangay = instances
            .GroupBy(i => i.BarangayId)
            .Select(g => new NameCount(
                barangayNames.GetValueOrDefault(g.Key, "?"),
                g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();

        var bracketLabels = await db.AgeBrackets.AsNoTracking()
            .Where(b => b.IsActive).OrderBy(b => b.SortOrder)
            .Select(b => b.Label).ToListAsync();
        bracketLabels.Add(UnknownAgeLabel);

        var bracketCounts = new (int Male, int Female)[bracketLabels.Count];
        foreach (var i in instances)
        {
            var idx = BracketIndex(i.OccurredAt, i.BirthDate, i.BracketOrder);
            var bucket = idx >= 0 ? idx : bracketLabels.Count - 1;
            if (i.Sex == "Male") bracketCounts[bucket].Male++; else bracketCounts[bucket].Female++;
        }
        var notRecordedCount = bracketCounts[bracketLabels.Count - 1].Male + bracketCounts[bracketLabels.Count - 1].Female;

        var perBracket = bracketLabels.Select((label, i) =>
            new NameSex(label, bracketCounts[i].Male, bracketCounts[i].Female)).ToList();

        var locationNames = await db.Locations.AsNoTracking()
            .Select(l => new { l.Id, l.Name }).ToDictionaryAsync(l => l.Id, l => l.Name);
        var topLocations = instances
            .Where(i => i.LocationId is not null)
            .GroupBy(i => i.LocationId!.Value)
            .Select(g => new NameCount(locationNames.GetValueOrDefault(g.Key, "?"), g.Count()))
            .OrderByDescending(x => x.Count).Take(8).ToList();

        var nonResidents = instances
            .Where(i => i.IsNonResident && i.HomeLgu is not null)
            .GroupBy(i => i.HomeLgu!)
            .ToDictionary(g => g.Key, g => g.Count());

        return new YearOverview(
            year, totalChildren, instances.Count, openCases,
            perMonth, perBarangay, perBracket, topLocations, nonResidents,
            notRecordedCount);
    }
}
