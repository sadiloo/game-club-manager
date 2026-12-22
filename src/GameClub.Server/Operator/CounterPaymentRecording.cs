using GameClub.Billing;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

public static class CounterPaymentRecording
{
    public const string DestinationCardRequiredCode = "destination_card_required";
    public const string DestinationCardInvalidCode = "destination_card_invalid";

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

        // ADJ-1 / Q3=A: normalise CardToCard destination ids once for all three branches.
        var trimmedDestByIndex = NormalizeCardToCardDestinations(payments);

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
                string? destId;
                if (tender.Method == PaymentMethod.CardToCard)
                {
                    if (tender.Index < 0
                        || tender.Index >= trimmedDestByIndex.Length
                        || trimmedDestByIndex[tender.Index] is null)
                    {
                        throw new ApiException(
                            StatusCodes.Status400BadRequest,
                            DestinationCardRequiredCode,
                            "Destination card is required for card-to-card payments.");
                    }

                    destId = trimmedDestByIndex[tender.Index];
                }
                else
                {
                    destId = input?.DestinationCardId;
                }

                lines.Add(new PaymentLineEntity
                {
                    Method = tender.Method,
                    AmountToman = tender.AmountToman,
                    DestinationCardId = destId,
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

                var index = tender.Index >= 0 && tender.Index < payments.Count
                    ? tender.Index
                    : 0;
                var pay = payments[index];
                var destId = tender.Method == PaymentMethod.CardToCard
                    ? trimmedDestByIndex[index]
                    : pay.DestinationCardId;
                lines.Add(new PaymentLineEntity
                {
                    Method = tender.Method,
                    AmountToman = tender.AmountToman,
                    DestinationCardId = destId,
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

        for (var i = 0; i < payments.Count; i++)
        {
            var pay = payments[i];
            var method = OperatorPaymentMethods.Parse(pay.Method);
            lines.Add(new PaymentLineEntity
            {
                Method = method,
                AmountToman = pay.AmountToman,
                DestinationCardId = method == PaymentMethod.CardToCard
                    ? trimmedDestByIndex[i]
                    : pay.DestinationCardId,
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

    /// <summary>
    /// For each CardToCard payment: null/empty/whitespace → <see cref="DestinationCardRequiredCode"/>;
    /// otherwise store the trimmed id at that index. Non-CardToCard slots stay null.
    /// </summary>
    private static string?[] NormalizeCardToCardDestinations(
        IReadOnlyList<OperatorBillService.PaymentInput> payments)
    {
        var trimmed = new string?[payments.Count];
        for (var i = 0; i < payments.Count; i++)
        {
            var pay = payments[i];
            if (OperatorPaymentMethods.Parse(pay.Method) != PaymentMethod.CardToCard)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(pay.DestinationCardId))
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    DestinationCardRequiredCode,
                    "Destination card is required for card-to-card payments.");
            }

            trimmed[i] = pay.DestinationCardId.Trim();
        }

        return trimmed;
    }
}
