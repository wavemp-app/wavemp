using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace WaveMP.Data.Queries;

internal static class ExpressionExtensions
{
    /// <summary>
    /// A predicate that holds when either predicate holds (<c>OR</c> in the database).
    /// </summary>
    public static Expression<Func<T, bool>> OrElse<T>(
        this Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        Expression body = Expression.OrElse(
            left.Body,
            ReplacingExpressionVisitor.Replace(right.Parameters[0], left.Parameters[0], right.Body));
        return Expression.Lambda<Func<T, bool>>(body, left.Parameters[0]);
    }

    /// <summary>
    /// The template with its second parameter replaced by the value of the argument for the same entry, e.g. a
    /// projection that takes the sort group of the entry, so the database computes the value inside the projection.
    /// </summary>
    public static Expression<Func<T, TResult>> Bind<T, TArgument, TResult>(
        this Expression<Func<T, TArgument, TResult>> template,
        Expression<Func<T, TArgument>> argument)
    {
        ParameterExpression entry = template.Parameters[0];
        Expression value = ReplacingExpressionVisitor.Replace(argument.Parameters[0], entry, argument.Body);
        Expression body = ReplacingExpressionVisitor.Replace(template.Parameters[1], value, template.Body);
        return Expression.Lambda<Func<T, TResult>>(body, entry);
    }
}
