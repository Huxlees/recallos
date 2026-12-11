namespace RecallOS.Api.Domain;

public sealed record CommunicationRequest(Channel Channel, string OperationKey, string Content, bool SimulateFailure);

public interface ICommunicationAdapter
{
    DeliveryStatus Record(CommunicationRequest request);
}

public sealed class LocalCommunicationAdapter : ICommunicationAdapter
{
    public DeliveryStatus Record(CommunicationRequest request) => request.SimulateFailure
        ? DeliveryStatus.SimulatedFailed : request.Channel == Channel.Manual ? DeliveryStatus.ManualRecorded : DeliveryStatus.SimulatedDelivered;
}
