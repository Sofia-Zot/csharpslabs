using System.Text.Json;

namespace SkipMaster.Messaging.Events;

internal sealed record QueueEnvelope(string Type, JsonElement Payload);
