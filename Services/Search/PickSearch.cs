using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace OpenQMS.Services.Search;

/// <summary>
/// Search-as-you-type boxes (1.8.0), server side: every typed word must appear (any order, any case) in one of the
/// item's fields, and the matches are sent a page at a time in the shape the boxes read
/// (<c>{ results: [{ id, text }], pagination: { more } }</c>).
/// </summary>
public static class PickSearch
{
    public const int PageSize = 20;

    /// <summary>The words of a search, lower case, at most 8 (a longer search adds nothing).</summary>
    public static string[] Words(string? q) =>
        (q ?? "").ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct().Take(8).ToArray();

    /// <summary>Keeps the rows where every word appears in at least one of <paramref name="fields"/>.</summary>
    public static IQueryable<T> MatchWords<T>(this IQueryable<T> query, string? q, params Expression<Func<T, string?>>[] fields)
    {
        foreach (var word in Words(q))
        {
            var x = Expression.Parameter(typeof(T), "x");
            Expression? any = null;
            foreach (var f in fields)
            {
                var value = new Swap(f.Parameters[0], x).Visit(f.Body)!;
                var test = Expression.AndAlso(
                    Expression.NotEqual(value, Expression.Constant(null, typeof(string))),
                    Expression.Call(Expression.Call(value, nameof(string.ToLower), Type.EmptyTypes),
                        typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!, Expression.Constant(word)));
                any = any == null ? test : Expression.OrElse(any, test);
            }
            if (any != null) query = query.Where(Expression.Lambda<Func<T, bool>>(any, x));
        }
        return query;
    }

    /// <summary>One page of an (already ordered) query, mapped to the boxes' shape.</summary>
    public static async Task<object> PageAsync<T>(IQueryable<T> ordered, int page, Func<T, (string Id, string Text)> map)
    {
        page = Math.Max(1, page);
        var rows = await ordered.Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync();
        return Shape(rows.Take(PageSize).Select(map), rows.Count > PageSize);
    }

    /// <summary>The boxes' shape for items already in memory (filtered and paged here).</summary>
    public static object PageOf(IEnumerable<(string Id, string Text)> items, string? q, int page)
    {
        var words = Words(q);
        var list = items.Where(i => words.All(w => i.Text.ToLowerInvariant().Contains(w))).ToList();
        page = Math.Max(1, page);
        return Shape(list.Skip((page - 1) * PageSize).Take(PageSize), list.Count > page * PageSize);
    }

    static object Shape(IEnumerable<(string Id, string Text)> items, bool more) =>
        new { results = items.Select(i => new { id = i.Id, text = i.Text }).ToList(), pagination = new { more } };

    sealed class Swap : ExpressionVisitor
    {
        private readonly ParameterExpression _from, _to;
        public Swap(ParameterExpression from, ParameterExpression to) { _from = from; _to = to; }
        protected override Expression VisitParameter(ParameterExpression node) => node == _from ? _to : node;
    }
}
