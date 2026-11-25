using System;

public abstract class DecisionNode<TContext, TResult>
{
    public abstract TResult Evaluate(TContext context);
}

public sealed class Decision<TContext, TResult> : DecisionNode<TContext, TResult>
{
    private readonly Func<TContext, bool> _condition;
    private readonly DecisionNode<TContext, TResult> _whenTrue;
    private readonly DecisionNode<TContext, TResult> _whenFalse;

    public Decision(Func<TContext, bool> condition, DecisionNode<TContext, TResult> whenTrue,
        DecisionNode<TContext, TResult> whenFalse)
    {
        _condition = condition;
        _whenTrue = whenTrue;
        _whenFalse = whenFalse;
    }

    public override TResult Evaluate(TContext context) =>
        (_condition(context) ? _whenTrue : _whenFalse).Evaluate(context);
}

public sealed class DecisionAction<TContext, TResult> : DecisionNode<TContext, TResult>
{
    private readonly TResult _action;

    public DecisionAction(TResult action) => _action = action;

    public override TResult Evaluate(TContext context) => _action;
}
