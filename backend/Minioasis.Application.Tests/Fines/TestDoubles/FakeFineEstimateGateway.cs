using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>The reads of the estimate, answering with what the test sets and recording each call.</summary>
internal sealed class FakeFineEstimateGateway : IFineEstimateGateway
{
    private int calls;

    /// <summary>0.50 for each day, no grace period, charged at the end of each period, no cap.</summary>
    public FinesGatewayResult<OverdueFineRules> Rules
    {
        get; set;
    } =
        FinesGatewayResult<OverdueFineRules>.Read(new OverdueFineRules(0.5m, 0, 1, false, 0m, false));

    public FinesGatewayResult<bool> IncludeGrace { get; set; } = FinesGatewayResult<bool>.Read(true);

    public IReadOnlySet<DateOnly> ClosedDays { get; set; } = new HashSet<DateOnly>();

    public FinesGatewayResult<IReadOnlySet<DateOnly>>? ClosedDaysAnswer
    {
        get; set;
    }

    public int Calls => calls;

    /// <summary>The category of each read of the fine rules, in order.</summary>
    public List<string> RuleReads { get; } = [];

    public int ClosedDayReads
    {
        get; private set;
    }

    public string? LastCategoryCode
    {
        get; private set;
    }

    public (DateOnly From, DateOnly To)? LastRange
    {
        get; private set;
    }

    public Task<FinesGatewayResult<OverdueFineRules>> ReadFineRulesAsync(string categoryCode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastCategoryCode = categoryCode;
        lock (RuleReads)
        {
            RuleReads.Add(categoryCode);
        }
        return Task.FromResult(Rules);
    }

    public Task<FinesGatewayResult<bool>> ReadFinesIncludeGracePeriodAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(IncludeGrace);
    }

    public Task<FinesGatewayResult<IReadOnlySet<DateOnly>>> ListClosedDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastRange = (from, to);
        ClosedDayReads++;
        return Task.FromResult(ClosedDaysAnswer ?? FinesGatewayResult<IReadOnlySet<DateOnly>>.Read(ClosedDays));
    }
}
