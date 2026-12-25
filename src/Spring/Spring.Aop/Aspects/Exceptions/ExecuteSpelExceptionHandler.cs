using Spring.Expressions;

namespace Spring.Aspects.Exceptions;

/// <summary>
/// Executes an abribtrary Spring Expression Language (SpEL) expression as an action when handling an exception.
/// </summary>
public class ExecuteSpelExceptionHandler : AbstractExceptionHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteSpelExceptionHandler"/> class.
    /// </summary>
    public ExecuteSpelExceptionHandler()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteSpelExceptionHandler"/> class.
    /// </summary>
    /// <param name="exceptionNames">The exception names.</param>
    public ExecuteSpelExceptionHandler(string[] exceptionNames)
        : base(exceptionNames)
    {
    }

    /// <summary>
    /// Handles the exception by evaluating the action expression.
    /// </summary>
    /// <remarks>
    /// The value of the expression is not used: <see cref="ExceptionHandlerAdvice"/> swallows the exception, so the
    /// method returns the default value of its return type. If the expression fails, the mistake is logged as an
    /// error and the original exception is rethrown.
    /// </remarks>
    /// <returns>The return value from handling the exception, if not rethrown or a new exception is thrown.</returns>
    public override object HandleException(IDictionary<string, object> callContextDictionary)
    {
        try
        {
            IExpression expression = Expression.Parse(ActionExpressionText);
            expression.GetValue(null, callContextDictionary);
        }
        catch (Exception e)
        {
            return RethrowOriginalException(callContextDictionary, e);
        }

        return "swallow";
    }
}
