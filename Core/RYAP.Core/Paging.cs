namespace RYAP.Core;

public static class Paging
{
    public static int PageCount(int itemCount, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        return Math.Max(1, (itemCount + pageSize - 1) / pageSize);
    }

    public static int ClampPage(int page, int itemCount, int pageSize) =>
        Math.Clamp(page, 1, PageCount(itemCount, pageSize));

    public static IReadOnlyList<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(items);

        var current = ClampPage(page, items.Count, pageSize);

        return [.. items.Skip((current - 1) * pageSize).Take(pageSize)];
    }
}
