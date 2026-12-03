using System;
using System.Text.Json;

namespace SkipMaster.Messaging.Events;

internal static class QueueMessageSerializer
{
    private const string AskResultType = "AskResult";
    private const string DayClosedType = "DayClosed";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static byte[] SerializeAskResult(AskResultMessage message)
    {
        var envelope = new QueueEnvelope(AskResultType, JsonSerializer.SerializeToElement(message, JsonOptions));
        return JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
    }

    public static byte[] SerializeDayClosed(DayClosedMessage message)
    {
        var envelope = new QueueEnvelope(DayClosedType, JsonSerializer.SerializeToElement(message, JsonOptions));
        return JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
    }

    public static object Deserialize(byte[] body)
    {
        QueueEnvelope? envelope = JsonSerializer.Deserialize<QueueEnvelope>(body, JsonOptions);
        if (envelope == null)
        {
            throw new MessageFormatException("Сообщение очереди пустое или не читается");
        }

        return envelope.Type switch
        {
            AskResultType => envelope.Payload.Deserialize<AskResultMessage>(JsonOptions)
                ?? throw new MessageFormatException("Пустое тело сообщения исхода опроса"),
            DayClosedType => envelope.Payload.Deserialize<DayClosedMessage>(JsonOptions)
                ?? throw new MessageFormatException("Пустое тело сообщения закрытия дня"),
            _ => throw new MessageFormatException($"Неизвестный тип сообщения: {envelope.Type}"),
        };
    }
}
