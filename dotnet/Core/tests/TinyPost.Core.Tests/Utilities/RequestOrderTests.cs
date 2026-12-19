using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class RequestOrderTests
{
    [Fact]
    public void 按集合内的id从小到大回填_不把不同集合排到一起()
    {
        var assigned = RequestOrder.BackfillSortOrder(new[]
        {
            new RequestOrderRef(5, 1),
            new RequestOrderRef(2, 1),
            new RequestOrderRef(9, 2),
            new RequestOrderRef(4, 2),
            new RequestOrderRef(3, 1),
        });
        int[] OrderIn(long collectionId) => assigned
            .Where(row => row.CollectionId == collectionId)
            .OrderBy(row => row.SortOrder)
            .Select(row => (int)row.Id)
            .ToArray();
        Assert.Equal(new[] { 2, 3, 5 }, OrderIn(1));
        Assert.Equal(new[] { 4, 9 }, OrderIn(2));
        Assert.Equal(new long[] { 0, 1, 2 }, assigned.Where(row => row.CollectionId == 1).Select(row => row.SortOrder).OrderBy(x => x).ToArray());
    }

    [Fact]
    public void 没有集合的请求单独按id编号()
    {
        var assigned = RequestOrder.BackfillSortOrder(new[]
        {
            new RequestOrderRef(8, null),
            new RequestOrderRef(1, null),
            new RequestOrderRef(3, 4),
        });
        var loose = assigned.Where(row => row.CollectionId == null).OrderBy(row => row.SortOrder).ToList();
        Assert.Equal(new long[] { 1, 8 }, loose.Select(row => row.Id).ToArray());
        Assert.Equal(new long[] { 0, 1 }, loose.Select(row => row.SortOrder).ToArray());
        Assert.Equal(0, assigned.First(row => row.Id == 3).SortOrder);
    }

    [Fact]
    public void 插在当前请求的下一行_末尾和找不到时接到最后()
    {
        Assert.Equal(new long[] { 1, 9, 2, 3 }, RequestOrder.InsertIdAfter(new long[] { 1, 2, 3 }, 1, 9).ToArray());
        Assert.Equal(new long[] { 1, 2, 9, 3 }, RequestOrder.InsertIdAfter(new long[] { 1, 2, 3 }, 2, 9).ToArray());
        Assert.Equal(new long[] { 1, 2, 3, 9 }, RequestOrder.InsertIdAfter(new long[] { 1, 2, 3 }, 3, 9).ToArray());
        Assert.Equal(new long[] { 1, 2, 3, 9 }, RequestOrder.InsertIdAfter(new long[] { 1, 2, 3 }, 8, 9).ToArray());
    }

    [Fact]
    public void 在同一列表内移动_目标不存在时保持原顺序()
    {
        Assert.Equal(new long[] { 2, 3, 1, 4 }, RequestOrder.MoveId(new long[] { 1, 2, 3, 4 }, 1, 3).ToArray());
        Assert.Equal(new long[] { 1, 4, 2, 3 }, RequestOrder.MoveId(new long[] { 1, 2, 3, 4 }, 4, 2).ToArray());
        Assert.Equal(new long[] { 1, 2, 3 }, RequestOrder.MoveId(new long[] { 1, 2, 3 }, 2, 2).ToArray());
        Assert.Equal(new long[] { 1, 2, 3 }, RequestOrder.MoveId(new long[] { 1, 2, 3 }, 9, 1).ToArray());
    }

    [Fact]
    public void 比较排序键()
    {
        Assert.True(RequestOrder.Compare((0, 2), (1, 1)) < 0);
        Assert.True(RequestOrder.Compare((1, 2), (1, 3)) < 0);
        Assert.Equal(0, RequestOrder.Compare((1, 2), (1, 2)));
    }
}
