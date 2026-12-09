using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class PagingTests
{
    private const int PageSize = 8;

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(75, 10)]
    public void PageCount_RoundsUpAndNeverDropsBelowOne(int items, int expected)
    {
        Paging.PageCount(items, PageSize).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-3, 1)]
    [InlineData(0, 1)]
    [InlineData(4, 4)]
    [InlineData(99, 10)]
    public void ClampPage_KeepsPageInRange(int page, int expected)
    {
        Paging.ClampPage(page, 75, PageSize).ShouldBe(expected);
    }

    [Fact]
    public void Page_ReturnsTheShortLastPage()
    {
        var items = Enumerable.Range(1, 75).ToList();

        var last = Paging.Page(items, 10, PageSize);

        last.ShouldBe([73, 74, 75]);
    }

    [Fact]
    public void Page_PastTheEndShowsTheLastPage()
    {
        var items = Enumerable.Range(1, 10).ToList();

        var page = Paging.Page(items, 7, PageSize);

        page.ShouldBe([9, 10]);
    }

    [Fact]
    public void PageCount_RejectsZeroPageSize()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Paging.PageCount(10, 0));
    }
}
