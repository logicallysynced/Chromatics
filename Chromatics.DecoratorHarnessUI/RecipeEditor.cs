using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Chromatics.Layers;
using RGB.NET.Core;

namespace Chromatics.DecoratorHarnessUI;

/// <summary>One argument of an effect that can be changed.</summary>
public sealed class RecipeSetting(string name, Type type, Expression original, string? rule)
{
    private object? _value = rule is null ? RecipeEditor.ConstantOf(original) : null;

    /// <summary>The parameter's name in the code.</summary>
    public string Name { get; } = name;

    /// <summary>Its type, without the question mark of a nullable one.</summary>
    public Type Type { get; } = Nullable.GetUnderlyingType(type) ?? type;

    /// <summary>The code that works the value out, such as <c>c.Leds / 6</c>. Null for a plain value.</summary>
    public string? Rule { get; } = rule;

    public bool FollowsRule { get; private set; } = rule is not null;

    /// <summary>The value, or null while it follows its rule.</summary>
    public object? Value
    {
        get => _value;
        set { _value = value; FollowsRule = false; }
    }

    public void FollowRule()
    {
        if (Rule is null) return;
        _value = null;
        FollowsRule = true;
    }

    internal Expression ToExpression() => FollowsRule ? original : Expression.Constant(_value, type);
}

/// <summary>
/// Takes a recipe apart into settings, and puts it together again as a recipe
/// to run or as code to paste into the catalog.
/// </summary>
public sealed class RecipeEditor
{
    private readonly EffectRecipe _recipe;
    private readonly Expression _call;
    private readonly Dictionary<Expression, RecipeSetting> _settings = [];
    private readonly int _highlights;

    public RecipeEditor(EffectRecipe recipe, int highlights)
    {
        _recipe = recipe;
        _highlights = highlights;
        IsConical = recipe.Gradient?.Conical ?? false;
        _call = WithoutConversion(recipe.Build.Body);

        switch (_call)
        {
            case NewExpression created: AddArguments(created.Constructor!, created.Arguments); break;
            case MethodCallExpression called: AddArguments(called.Method, called.Arguments); break;
            case MemberInitExpression initialised:
                AddArguments(initialised.NewExpression.Constructor!, initialised.NewExpression.Arguments);
                foreach (var binding in initialised.Bindings.Cast<MemberAssignment>())
                    Add(binding.Member.Name, binding.Expression);
                break;
            default: throw new NotSupportedException($"A recipe has to create its effect or call a method, not {_call.NodeType}.");
        }
    }

    public IReadOnlyCollection<RecipeSetting> Settings => _settings.Values;

    public bool HasGradient => _recipe.Gradient is not null;
    public bool IsConical { get; set; }

    private void AddArguments(MethodBase method, IReadOnlyList<Expression> arguments)
    {
        foreach (var (parameter, argument) in method.GetParameters().Zip(arguments)) Add(parameter.Name!, argument);
    }

    private void Add(string name, Expression argument)
    {
        // Colours have their own editor, and this flag has no visible effect.
        var type = Nullable.GetUnderlyingType(argument.Type) ?? argument.Type;
        if (name == "updateIfDisabled" || !(type.IsEnum || type == typeof(bool) || type == typeof(int) || type == typeof(float) || type == typeof(double)))
            return;

        _settings[argument] = new RecipeSetting(name, argument.Type, argument, IsConstant(argument) ? null : Print(argument));
    }

    /// <summary>The recipe with the changed settings.</summary>
    /// <param name="highlights">How many highlight colours it gets.</param>
    public EffectRecipe Build(int highlights)
    {
        var body = new Replacer(_settings).Visit(_recipe.Build.Body)!;
        return new EffectRecipe(Expression.Lambda<Func<EffectContext, IDecorator>>(body, _recipe.Build.Parameters), Gradient(highlights));
    }

    private GradientShape? Gradient(int highlights)
    {
        if (_recipe.Gradient is not { } shape) return null;
        if (highlights == _highlights) return shape with { Conical = IsConical };

        // The stops were placed for another number of colours, so space them evenly.
        return new GradientShape(IsConical, [.. Enumerable.Range(0, highlights + 1).Select(i => ((float)Math.Round(i / (double)highlights, 2), i))]);
    }

    /// <summary>The arguments of a catalog entry's recipe, as code.</summary>
    public string PrintRecipe(int highlights)
    {
        var code = $"c => {Print(_call)}";
        if (Gradient(highlights) is not { } shape) return code;

        var stops = string.Join(", ", shape.Stops.Select(s => $"({PrintValue(s.Offset)}, {s.Color})"));
        return $"{code}, new(Conical: {PrintValue(shape.Conical)}, {stops})";
    }

    private string Print(Expression e)
    {
        if (_settings.TryGetValue(e, out var setting) && !setting.FollowsRule) return PrintValue(setting.Value);

        return e switch
        {
            UnaryExpression { NodeType: ExpressionType.Convert } u when IsImplicit(u.Operand.Type, u.Type) => Print(u.Operand),
            UnaryExpression { NodeType: ExpressionType.Convert } u => $"({NameOf(u.Type)}){PrintOperand(u.Operand)}",
            ConstantExpression c => PrintValue(c.Value),
            ParameterExpression p => p.Name!,
            MemberExpression { Expression: { } owner } m => $"{Print(owner)}.{m.Member.Name}",
            BinaryExpression { NodeType: ExpressionType.ArrayIndex } b => $"{Print(b.Left)}[{Print(b.Right)}]",
            BinaryExpression b => $"{PrintOperand(b.Left)} {Operator(b.NodeType)} {PrintOperand(b.Right)}",
            NewExpression n => $"new {NameOf(n.Type)}({PrintAll(n.Arguments)})",
            MethodCallExpression { Object: null } m => $"{NameOf(m.Method.DeclaringType!)}.{m.Method.Name}({PrintAll(m.Arguments)})",
            MemberInitExpression i => $"{Print(i.NewExpression)} {{ {string.Join(", ", i.Bindings.Cast<MemberAssignment>().Select(b => $"{b.Member.Name} = {Print(b.Expression)}"))} }}",
            _ => throw new NotSupportedException($"The harness cannot print {e.NodeType} in a recipe yet: {e}"),
        };
    }

    // Here a cast from int to double has to be written out. The compiler adds it by
    // itself, but without it 5 / 2 is a division of whole numbers.
    private string PrintOperand(Expression e) => e switch
    {
        BinaryExpression { NodeType: not ExpressionType.ArrayIndex } => $"({Print(e)})",
        UnaryExpression { NodeType: ExpressionType.Convert } u => $"({NameOf(u.Type)}){PrintOperand(u.Operand)}",
        _ => Print(e),
    };

    // Whether an argument of one type fits a parameter of the other without a cast.
    private static bool IsImplicit(Type from, Type to)
    {
        if (to.IsAssignableFrom(from)) return true;
        if (Nullable.GetUnderlyingType(from) is { } inner)
            return Nullable.GetUnderlyingType(to) is { } target && IsImplicit(inner, target);
        to = Nullable.GetUnderlyingType(to) ?? to;
        return from == to || (from == typeof(int) && (to == typeof(float) || to == typeof(double))) || (from == typeof(float) && to == typeof(double));
    }

    private string PrintAll(IEnumerable<Expression> arguments) => string.Join(", ", arguments.Select(Print));

    private static string Operator(ExpressionType type) => type switch
    {
        ExpressionType.Add => "+",
        ExpressionType.Subtract => "-",
        ExpressionType.Multiply => "*",
        ExpressionType.Divide => "/",
        _ => throw new NotSupportedException($"The harness cannot print {type} in a recipe yet."),
    };

    internal static string PrintValue(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
        IFormattable number and (int or double) => number.ToString(null, CultureInfo.InvariantCulture),
        Enum e => $"{NameOf(e.GetType())}.{e}",
        _ => throw new NotSupportedException($"The harness cannot print a {value.GetType().Name} in a recipe yet."),
    };

    private static string NameOf(Type type) =>
        Nullable.GetUnderlyingType(type) is { } inner ? $"{NameOf(inner)}?"
        : type == typeof(int) ? "int" : type == typeof(float) ? "float" : type == typeof(double) ? "double"
        : type.DeclaringType is { } outer ? $"{NameOf(outer)}.{type.Name}" : type.Name;

    private static Expression WithoutConversion(Expression e) =>
        e is UnaryExpression { NodeType: ExpressionType.Convert } u ? WithoutConversion(u.Operand) : e;

    private static bool IsConstant(Expression e) => WithoutConversion(e) is ConstantExpression;

    internal static object? ConstantOf(Expression e) => ((ConstantExpression)WithoutConversion(e)).Value;

    private sealed class Replacer(Dictionary<Expression, RecipeSetting> settings) : ExpressionVisitor
    {
        public override Expression? Visit(Expression? node) =>
            node is not null && settings.TryGetValue(node, out var setting) ? setting.ToExpression() : base.Visit(node);
    }
}
