using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Calculator: two values, A and B, each shown in binary, hex and decimal and editable in any of them, and the
/// result of an operation on them with the flags a 6502 would set. It only binds <see cref="CalculatorMath"/> to the
/// view. It touches nothing of the build or the career, and nothing it holds is kept.
/// </summary>
public sealed partial class CalculatorViewModel : ObservableObject
{
    public CalculatorViewModel()
    {
        A = new CalculatorOperand(this, editable: true);
        B = new CalculatorOperand(this, editable: true);
        Result = new CalculatorOperand(this, editable: false);
        Operations =
        [
            new(CalculatorOperation.Add, "+"), new(CalculatorOperation.Subtract, "−"),
            new(CalculatorOperation.And, "AND"), new(CalculatorOperation.Or, "OR"), new(CalculatorOperation.Xor, "XOR"),
            new(CalculatorOperation.ShiftLeft, "ASL"), new(CalculatorOperation.ShiftRight, "LSR"),
            new(CalculatorOperation.RotateLeft, "ROL"), new(CalculatorOperation.RotateRight, "ROR"),
        ];
        SelectedOperation = Operations[0];
        Recompute();
    }

    public CalculatorOperand A { get; }

    public CalculatorOperand B { get; }

    /// <summary>The result of the operation on A and B, read-only.</summary>
    public CalculatorOperand Result { get; }

    /// <summary>The operations to choose from, in the order shown.</summary>
    public IReadOnlyList<CalculatorOperationItem> Operations { get; }

    [ObservableProperty]
    public partial CalculatorOperationItem SelectedOperation { get; set; }

    /// <summary>The selected operation; shifts and rotations act on A.</summary>
    public CalculatorOperation Operation
    {
        get => SelectedOperation.Operation;
        set => SelectedOperation = Operations.First(item => item.Operation == value);
    }

    [ObservableProperty]
    public partial CalculatorWidth Width { get; set; }

    /// <summary>Whether the decimal reads as two's complement.</summary>
    [ObservableProperty]
    public partial bool IsSigned { get; set; }

    /// <summary>The carry a rotation shifts in.</summary>
    [ObservableProperty]
    public partial bool CarryIn { get; set; }

    [ObservableProperty]
    public partial bool Carry { get; private set; }

    [ObservableProperty]
    public partial bool Zero { get; private set; }

    [ObservableProperty]
    public partial bool Negative { get; private set; }

    [ObservableProperty]
    public partial bool Overflow { get; private set; }

    /// <summary>Whether the width is 16 bits, for the view's toggle.</summary>
    public bool IsWord
    {
        get => Width == CalculatorWidth.Word;
        set => Width = value ? CalculatorWidth.Word : CalculatorWidth.Byte;
    }

    partial void OnSelectedOperationChanged(CalculatorOperationItem value)
    {
        OnPropertyChanged(nameof(Operation));
        Recompute();
    }

    partial void OnWidthChanged(CalculatorWidth value)
    {
        OnPropertyChanged(nameof(IsWord));
        A.Retruncate();
        B.Retruncate();
        Recompute();
    }

    partial void OnIsSignedChanged(bool value)
    {
        A.Refresh();
        B.Refresh();
        Recompute();
    }

    partial void OnCarryInChanged(bool value) => Recompute();

    internal void Recompute()
    {
        if (Result is null)
            return;
        var result = CalculatorMath.Compute(Operation, A.Value, B.Value, Width, CarryIn);
        Result.SetValue(result.Value);
        Carry = result.Flags.Carry;
        Zero = result.Flags.Zero;
        Negative = result.Flags.Negative;
        Overflow = result.Flags.Overflow;
    }
}

/// <summary>An operation and the text on its button.</summary>
public sealed record CalculatorOperationItem(CalculatorOperation Operation, string Label);

/// <summary>
/// One value of the Calculator in the three bases. Typing in one base updates the other two and leaves the typed text
/// as it is; text that is no value is flagged and the others keep the last good value.
/// </summary>
public sealed partial class CalculatorOperand : ObservableObject
{
    private readonly CalculatorViewModel _owner;
    private readonly bool _editable;

    internal CalculatorOperand(CalculatorViewModel owner, bool editable)
    {
        _owner = owner;
        _editable = editable;
        Show(except: null);
    }

    /// <summary>The value, unsigned, at the width.</summary>
    public int Value { get; private set; }

    [ObservableProperty]
    public partial string Binary { get; set; } = "";

    [ObservableProperty]
    public partial string Hex { get; set; } = "";

    [ObservableProperty]
    public partial string Decimal { get; set; } = "";

    [ObservableProperty]
    public partial bool BinaryInvalid { get; private set; }

    [ObservableProperty]
    public partial bool HexInvalid { get; private set; }

    [ObservableProperty]
    public partial bool DecimalInvalid { get; private set; }

    /// <summary>Whether the player can type here.</summary>
    public bool IsEditable => _editable;

    partial void OnBinaryChanged(string value) => Typed(CalculatorBase.Binary, value);

    partial void OnHexChanged(string value) => Typed(CalculatorBase.Hex, value);

    partial void OnDecimalChanged(string value) => Typed(CalculatorBase.Decimal, value);

    internal void SetValue(int value)
    {
        Value = CalculatorMath.Truncate(value, _owner.Width);
        Show(except: null);
    }

    internal void Retruncate() => SetValue(Value);

    internal void Refresh() => Show(except: null);

    private bool _showing;

    private void Typed(CalculatorBase numeralBase, string text)
    {
        if (_showing)
            return;
        var ok = CalculatorMath.TryParse(numeralBase, text, _owner.Width, _owner.IsSigned, out var value);
        switch (numeralBase)
        {
            case CalculatorBase.Binary: BinaryInvalid = !ok; break;
            case CalculatorBase.Hex: HexInvalid = !ok; break;
            default: DecimalInvalid = !ok; break;
        }

        if (!ok)
            return;
        Value = value;
        Show(except: numeralBase);
        _owner.Recompute();
    }

    /// <summary>Writes the value in every base but <paramref name="except"/>, the one being typed in.</summary>
    private void Show(CalculatorBase? except)
    {
        _showing = true;
        try
        {
            var width = _owner.Width;
            if (except != CalculatorBase.Binary)
            {
                Binary = CalculatorMath.ToBinary(Value, width);
                BinaryInvalid = false;
            }

            if (except != CalculatorBase.Hex)
            {
                Hex = CalculatorMath.ToHex(Value, width);
                HexInvalid = false;
            }

            if (except != CalculatorBase.Decimal)
            {
                Decimal = CalculatorMath.ToDecimal(Value, width, _owner.IsSigned);
                DecimalInvalid = false;
            }
        }
        finally
        {
            _showing = false;
        }
    }
}
