using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>请求项排序算法（等价 requestOrder.ts）。</summary>
public static class RequestOrder
{
    /// <summary>按集合分组，组内按 id 升序分配 0..n-1（保持集合首次出现顺序）。</summary>
    public static IReadOnlyList<AssignedRequestOrder> BackfillSortOrder(IEnumerable<RequestOrderRef>? rows)
    {
        var order = new List<long?>();
        var groups = new Dictionary<long, List<RequestOrderRef>>();
        List<RequestOrderRef>? nullGroup = null;
        foreach (var row in rows ?? Enumerable.Empty<RequestOrderRef>())
        {
            if (row == null) continue;
            List<RequestOrderRef> group;
            if (row.CollectionId.HasValue)
            {
                if (!groups.TryGetValue(row.CollectionId.Value, out group!))
                {
                    group = new List<RequestOrderRef>();
                    groups[row.CollectionId.Value] = group;
                    order.Add(row.CollectionId.Value);
                }
            }
            else
            {
                if (nullGroup == null)
                {
                    nullGroup = new List<RequestOrderRef>();
                    order.Add(null);
                }
                group = nullGroup;
            }
            group.Add(row);
        }

        var assigned = new List<AssignedRequestOrder>();
        foreach (var key in order)
        {
            var group = key.HasValue ? groups[key.Value] : nullGroup!;
            var sorted = group.OrderBy(r => r.Id).ToList();
            for (var index = 0; index < sorted.Count; index++)
            {
                assigned.Add(new AssignedRequestOrder(sorted[index].Id, sorted[index].CollectionId, index));
            }
        }
        return assigned;
    }

    /// <summary>把 newId 插到 afterId 的下一行；afterId 不在列表中时接到末尾。</summary>
    public static IReadOnlyList<long> InsertIdAfter(IReadOnlyList<long>? ids, long afterId, long newId)
    {
        var list = ids?.ToList() ?? new List<long>();
        var index = list.IndexOf(afterId);
        if (index < 0)
        {
            list.Add(newId);
            return list;
        }
        list.Insert(index + 1, newId);
        return list;
    }

    /// <summary>把 activeId 移到 overId 当前的位置；无效 id 或同位时原样返回副本。</summary>
    public static IReadOnlyList<long> MoveId(IReadOnlyList<long>? ids, long activeId, long overId)
    {
        var list = ids?.ToList() ?? new List<long>();
        var from = list.IndexOf(activeId);
        var to = list.IndexOf(overId);
        if (from < 0 || to < 0 || from == to) return list;
        var moved = list[from];
        list.RemoveAt(from);
        list.Insert(to, moved);
        return list;
    }

    /// <summary>比较排序键：sort_order 升序，其次 id 升序。</summary>
    public static int Compare((int SortOrder, long Id) a, (int SortOrder, long Id) b)
    {
        var byOrder = a.SortOrder.CompareTo(b.SortOrder);
        return byOrder != 0 ? byOrder : a.Id.CompareTo(b.Id);
    }
}
