using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The game's first modal popup: an undo or a redo needs a copy the Inventory no longer holds
/// (<see cref="CopyNeeded"/>), and it offers to buy one, at the step's grade and the current price. Buying sends the
/// command again with <c>BuyMissing</c>; refusing changes nothing. Its texts are translated again when the language changes.
/// </summary>
public sealed partial class CopyNeededViewModel : ObservableObject, IDisposable
{
    private readonly bool _equipmentGrade;
    private readonly Action<CopyNeededViewModel> _buy;
    private readonly Action<CopyNeededViewModel> _refuse;

    /// <param name="needed">What the logic thread told.</param>
    /// <param name="part">The part's data, for its names; <see langword="null"/> if the game does not know it.</param>
    /// <param name="localizer">Translates the texts.</param>
    /// <param name="money">The career's money now.</param>
    /// <param name="buy">Buys the copy: the popup is closed and the command sent again.</param>
    /// <param name="refuse">Closes the popup and changes nothing.</param>
    public CopyNeededViewModel(
        CopyNeeded needed, PartData? part, Localizer localizer, Money money,
        Action<CopyNeededViewModel> buy, Action<CopyNeededViewModel> refuse)
    {
        Needed = needed;
        _buy = buy;
        _refuse = refuse;
        var step = new Message(needed.Step.Key, [.. needed.Step.Arguments.Select(Workbenches.WorkbenchViewModel.ToMessageArgument)]);
        var undo = needed.Direction == UndoDirection.Undo;
        Title = new MessageText(localizer, new Message("core.ui.copy-needed.title"));
        Sentence = new MessageText(localizer, new Message(
            undo ? "core.ui.copy-needed.undo-sentence" : "core.ui.copy-needed.redo-sentence", MessageArgument.Message("step", step)));
        Prompt = new MessageText(localizer, new Message("core.ui.copy-needed.message"));
        var partName = MessageArgument.Key("part", part?.NameKey ?? needed.PartId);
        Part = new MessageText(localizer, new Message(part?.NameKey ?? needed.PartId));
        var named = needed.Grade is not null && part?.IsImplicitGrade(needed.Grade) != true;
        if (named && needed.Grade is { } gradeId)
            Grade = new MessageText(localizer, new Message(part?.Grade(gradeId)?.NameKey ?? gradeId));
        var price = ShopViewModel.PriceMessage(needed.Price);
        Price = new MessageText(localizer, new Message("core.ui.copy-needed.price", MessageArgument.Message("price", price)));
        BuyLabel = new MessageText(localizer, new Message("core.ui.copy-needed.buy", MessageArgument.Message("price", price)));
        RefuseLabel = new MessageText(localizer, new Message("core.ui.copy-needed.refuse"));
        _equipmentGrade = part is { IsEquipment: true } && needed.Grade is not null && IndexOfGrade(part, needed.Grade) > 0;
        // The logic thread's refusal (not for sale yet) holds whatever the money; short of it, the balance decides.
        _refusal = needed.RefusalKey is { } key
            ? new Message(key, !named || needed.Grade is not { } grade ? [partName] : [partName, part?.Grade(grade)?.NameKey is { } gradeKey ? MessageArgument.Key("grade", gradeKey) : MessageArgument.Raw("grade", grade)])
            : null;
        _reasonMessage = _refusal ?? new Message(RejectionKeys.MoneyNotPositive, partName);
        _localizer = localizer;
        OnMoney(money);
    }

    private readonly Localizer _localizer;
    private readonly Message _reasonMessage;
    private readonly Message? _refusal;
    private bool _moneyKnown;

    /// <summary>What the logic thread told.</summary>
    public CopyNeeded Needed { get; }

    /// <summary>The title, short enough for one line of the frame: the same for an undo and a redo.</summary>
    public MessageText Title { get; }

    /// <summary>The sentence under the title: what could not be undone or redone.</summary>
    public MessageText Sentence { get; }

    /// <summary>What is wrong, in a sentence.</summary>
    public MessageText Prompt { get; }

    /// <summary>The part's name.</summary>
    public MessageText Part { get; }

    /// <summary>The grade's name; <see langword="null"/> for a part without grades.</summary>
    public MessageText? Grade { get; }

    /// <summary>The price of a copy now.</summary>
    public MessageText Price { get; }

    /// <summary>The buy button's text, with the price.</summary>
    public MessageText BuyLabel { get; }

    /// <summary>The refuse button's text.</summary>
    public MessageText RefuseLabel { get; }

    /// <summary>Whether a copy can be bought: the Shop sells it, and not a better grade of equipment out of a balance of zero or less.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuyCommand))]
    public partial bool CanBuy { get; private set; }

    /// <summary>Why the buy button is greyed; <see langword="null"/> while a copy can be bought.</summary>
    [ObservableProperty]
    public partial MessageText? Reason { get; private set; }

    /// <summary>Follows the career's money: the buy button is greyed, with its reason, while it is short.</summary>
    public void OnMoney(Money money)
    {
        var canBuy = _refusal is null && (!_equipmentGrade || money.Cents > 0);
        if (_moneyKnown && canBuy == CanBuy)
            return;
        _moneyKnown = true;
        CanBuy = canBuy;
        Reason?.Dispose();
        Reason = canBuy ? null : new MessageText(_localizer, _reasonMessage);
    }

    /// <summary>Buys a copy and plays the step: the command is sent again with <c>BuyMissing</c>.</summary>
    [RelayCommand(CanExecute = nameof(CanBuy))]
    public void Buy() => _buy(this);

    /// <summary>Closes the popup; nothing changes and the stacks stay.</summary>
    [RelayCommand]
    public void Refuse() => _refuse(this);

    public void Dispose()
    {
        Title.Dispose();
        Sentence.Dispose();
        Prompt.Dispose();
        Part.Dispose();
        Grade?.Dispose();
        Price.Dispose();
        BuyLabel.Dispose();
        RefuseLabel.Dispose();
        Reason?.Dispose();
    }

    private static int IndexOfGrade(PartData part, string grade)
    {
        for (var index = 0; index < part.Grades.Count; index++)
        {
            if (part.Grades[index].Id == grade) return index;
        }
        return -1;
    }
}
