using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Expenses;

public static class RequestNumbers
{
    /// <summary>
    /// The next number of the year. Call it inside a transaction: others wait until it ends, so no number is given
    /// twice, and one that is rolled back is used again.
    /// </summary>
    public static async Task<string> NextAsync(
        FemsDbContext db, int year, DateTime utcNow, long? userId, CancellationToken cancellationToken)
    {
        var numbers = await db.Database.SqlQuery<int>($"""
            SET NOCOUNT ON;
            DECLARE @next TABLE (Number int);
            UPDATE RequestNumberSequences WITH (UPDLOCK, SERIALIZABLE)
                SET LastNumber = LastNumber + 1, UpdatedAt = {utcNow}, UpdatedBy = {userId}
                OUTPUT inserted.LastNumber INTO @next
                WHERE [Year] = {year};
            IF @@ROWCOUNT = 0
                INSERT INTO RequestNumberSequences ([Year], LastNumber, CreatedAt, CreatedBy)
                    OUTPUT inserted.LastNumber INTO @next
                    VALUES ({year}, 1, {utcNow}, {userId});
            SELECT Number AS Value FROM @next;
            """).ToListAsync(cancellationToken);
        return $"REQ-{year}-{numbers.Single():D6}";
    }
}
