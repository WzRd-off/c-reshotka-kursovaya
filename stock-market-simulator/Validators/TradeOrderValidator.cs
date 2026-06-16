using FluentValidation;
using stock_market_simulator.ViewModels;

namespace stock_market_simulator.Validators;

public class TradeOrderValidator : AbstractValidator<TradeOrderModel>
{
    public TradeOrderValidator()
    {
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Кількість має бути більше нуля.");

        RuleFor(x => x)
            .Must(x => x.Operation != "Buy" || x.Quantity * x.Price <= x.Balance)
            .WithMessage("Недостатньо коштів для купівлі.")
            .When(x => x.Operation == "Buy");

        RuleFor(x => x)
            .Must(x => x.Operation != "Sell" || x.Quantity <= x.HoldingQuantity)
            .WithMessage("Недостатня кількість активу для продажу.")
            .When(x => x.Operation == "Sell");
    }
}
