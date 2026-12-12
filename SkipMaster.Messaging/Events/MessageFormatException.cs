using System;

namespace SkipMaster.Messaging.Events;

/// <summary>
/// Сообщение очереди не читается - повторная доставка бессмысленна.
/// </summary>
internal sealed class MessageFormatException(string message) : Exception(message);
