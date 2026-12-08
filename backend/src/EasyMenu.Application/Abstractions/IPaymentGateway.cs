namespace EasyMenu.Application.Abstractions;

/// <summary>Charges an order or a reservation (constitution V: simulated in the MVP, behind this interface for a real gateway later).</summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken);
}

/// <param name="ReferenceId">What is being paid: an order or a reservation (002 R7).</param>
public sealed record PaymentRequest(Guid EstablishmentId, Guid ReferenceId, long AmountCents);

public sealed record PaymentResult(bool Approved, string? TransactionId);
