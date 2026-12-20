using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

public static class CounterPaymentRecording
{
    public static List<PaymentLineEntity> BuildPaymentLines(
        IReadOnlyList<OperatorBillService.PaymentInput> payments,
        AllocationResult? allocation,
        Guid? customerId,
        long? collectibleToman = null)
    {
        foreach (var pay in payments)
        {
            if (pay.AmountToman <= 0)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "payment_invalid", "Payment amounts must be positive.");
            }
        }

        var lines = new List<PaymentLineEntity>(payments.Count);
        if (allocation is { IsValid: true, Tenders.Count: > 0 })
        {
            foreach (var tender in allocation.Tenders)
            {
                if (!tender.Accepted || tender.AmountToman <= 0)
                {
                    continue;
                }

                var input = tender.Index >= 0 && tender.Index < payments.Count
                    ? payments[tender.Index]
                    : null;
                lines.Add(new PaymentLineEntity
                {
                    Method = tender.Method,
                    AmountToman = tender.AmountToman,
                    DestinationCardId = input?.DestinationCardId,
                    Reference = input?.Reference,
                    ConfirmationStatus = tender.Method == PaymentMethod.CardToCard
                        ? PaymentConfirmationStatus.Pending
                        : PaymentConfirmationStatus.Settled,
                    WalletCustomerId = tender.Method == PaymentMethod.Wallet ? customerId : null,
                    WalletRealDrawnToman = tender.Method == PaymentMethod.Wallet ? tender.RealDrawnToman : 0,
                    WalletGiftDrawnToman = tender.Method == PaymentMethod.Wallet ? tender.GiftDrawnToman : 0,
                });
            }

            return lines;
        }

        // N1: walk-in / allocation-null — derive effective cash via Split (Q5).
        IReadOnlyList<TenderResult>? effective = null;
        if (collectibleToman is long payable)
        {
            var tenders = new List<Tender>(payments.Count);
            foreach (var pay in payments)
            {
                tenders.Add(new Tender(OperatorPaymentMethods.Parse(pay.Method), pay.AmountToman));
            }

            var split = PaymentSplitter.Split(payable, tenders);
            if (split.IsValid)
            {
                effective = split.Tenders;
            }
        }

        if (effective is not null)
        {
            foreach (var tender in effective)
            {
                if (!tender.Accepted || tender.AmountToman <= 0)
                {
                    continue;
                }

                var pay = tender.Index >= 0 && tender.Index < payments.Count
                    ? payments[tender.Index]
                    : payments[0];
                lines.Add(new PaymentLineEntity
                {
                    Method = tender.Method,
                    AmountToman = tender.AmountToman,
                    DestinationCardId = pay.DestinationCardId,
                    Reference = pay.Reference,
                    ConfirmationStatus = tender.Method == PaymentMethod.CardToCard
                        ? PaymentConfirmationStatus.Pending
                        : PaymentConfirmationStatus.Settled,
                    WalletCustomerId = tender.Method == PaymentMethod.Wallet ? customerId : null,
                    WalletRealDrawnToman = 0,
                    WalletGiftDrawnToman = 0,
                });
            }

            return lines;
        }

        foreach (var pay in payments)
        {
            var method = OperatorPaymentMethods.Parse(pay.Method);
            lines.Add(new PaymentLineEntity
            {
                Method = method,
                AmountToman = pay.AmountToman,
                DestinationCardId = pay.DestinationCardId,
                Reference = pay.Reference,
                ConfirmationStatus = method == PaymentMethod.CardToCard
                    ? PaymentConfirmationStatus.Pending
                    : PaymentConfirmationStatus.Settled,
                WalletCustomerId = method == PaymentMethod.Wallet ? customerId : null,
                WalletRealDrawnToman = 0,
                WalletGiftDrawnToman = 0,
            });
        }

        return lines;
    }
}
