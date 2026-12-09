using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Serialización binaria de los mensajes de red. Formato: versión (1 byte), tipo de mensaje y
    /// carga. Las cartas viajan como su id (1 byte), así que una vista completa ocupa unos
    /// cientos de bytes como mucho (cabe en un RPC de Fusion de 512 bytes en el caso normal).
    /// Cualquier dato inválido lanza <see cref="NetProtocolException"/>.
    /// </summary>
    public static class NetCodec
    {
        /// <summary>Versión del protocolo; cámbiala si cambia el formato.</summary>
        public const int ProtocolVersion = 1;

        private const int TagSeatAssigned = 1;
        private const int TagUpdate = 2;
        private const int TagPlayCard = 3;
        private const int TagRejected = 4;
        private const int TagLobbyHello = 5;
        private const int TagLobbyState = 6;
        private const int TagLobbyStart = 7;
        private const int TagLobbyRejected = 8;
        private const int TagReady = 9;
        private const int TagAbandoned = 10;
        private const int TagRematch = 11;
        private const int TagRematchStart = 12;
        private const int TagAuditCommit = 13;
        private const int TagAuditReveal = 14;
        private const int CommandPlay = 0;
        private const int CommandNextRound = 1;

        private const int EvRoundStarted = 1;
        private const int EvHandDealt = 2;
        private const int EvTableDealt = 3;
        private const int EvDealerTableEscoba = 4;
        private const int EvCardPlayed = 5;
        private const int EvCardsCaptured = 6;
        private const int EvTurnChanged = 7;
        private const int EvTableAwarded = 8;
        private const int EvRoundScored = 9;
        private const int EvGameOver = 10;
        private const int EvHiddenHandDealt = 11;

        // ---- Mensajes ----

        /// <summary>Serializa un mensaje.</summary>
        public static byte[] Serialize(NetMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            var w = new ByteWriter();
            w.WriteByte(ProtocolVersion);
            switch (message)
            {
                case SeatAssignedMessage seat:
                    w.WriteByte(TagSeatAssigned);
                    w.WriteSmall(seat.Seat);
                    break;
                case UpdateMessage update:
                    w.WriteByte(TagUpdate);
                    w.WriteByte(update.Events.Count);
                    foreach (GameEvent e in update.Events)
                    {
                        WriteEvent(w, e);
                    }

                    WriteView(w, update.View);
                    break;
                case PlayCardMessage play:
                    w.WriteByte(TagPlayCard);
                    WriteCommand(w, play.Command);
                    break;
                case RejectedMessage rejected:
                    w.WriteByte(TagRejected);
                    w.WriteByte((int)rejected.Error);
                    break;
                case LobbyHelloMessage hello:
                    w.WriteByte(TagLobbyHello);
                    w.WriteString(hello.Name);
                    w.WriteInt(hello.Rating);
                    w.WriteString(hello.PlayerId);
                    break;
                case LobbyStateMessage state:
                    w.WriteByte(TagLobbyState);
                    w.WriteByte(state.Capacity);
                    w.WriteBool(state.Teams);
                    w.WriteByte(state.PresetIndex);
                    w.WriteSmall(state.YourSeat);
                    WriteNames(w, state.Names);
                    WriteRatings(w, state.Ratings);
                    WritePlayerIds(w, state.PlayerIds);
                    break;
                case LobbyStartMessage start:
                    w.WriteByte(TagLobbyStart);
                    w.WriteByte(start.Capacity);
                    w.WriteBool(start.Teams);
                    w.WriteByte(start.PresetIndex);
                    w.WriteSmall(start.YourSeat);
                    foreach (bool human in start.IsHuman)
                    {
                        w.WriteBool(human);
                    }

                    WriteNames(w, start.Names);
                    WriteRatings(w, start.Ratings);
                    WritePlayerIds(w, start.PlayerIds);
                    break;
                case LobbyRejectedMessage lobbyRejected:
                    w.WriteByte(TagLobbyRejected);
                    w.WriteByte((int)lobbyRejected.Error);
                    break;
                case ReadyMessage _:
                    w.WriteByte(TagReady);
                    break;
                case AuditCommitMessage commit:
                    w.WriteByte(TagAuditCommit);
                    WriteBytes(w, commit.Commitment);
                    break;
                case AuditRevealMessage reveal:
                    w.WriteByte(TagAuditReveal);
                    w.WriteInt((int)(uint)(reveal.Seed & 0xFFFFFFFFUL));
                    w.WriteInt((int)(uint)(reveal.Seed >> 32));
                    WriteBytes(w, reveal.Salt);
                    w.WriteInt(reveal.Commands.Count);
                    foreach (IGameCommand command in reveal.Commands)
                    {
                        if (command is PlayCardCommand play)
                        {
                            w.WriteByte(CommandPlay);
                            WriteCommand(w, play);
                        }
                        else
                        {
                            w.WriteByte(CommandNextRound);
                            w.WriteSmall(command.Seat);
                        }
                    }

                    break;
                case RematchMessage _:
                    w.WriteByte(TagRematch);
                    break;
                case RematchStartMessage _:
                    w.WriteByte(TagRematchStart);
                    break;
                case AbandonedMessage abandoned:
                    w.WriteByte(TagAbandoned);
                    w.WriteSmall(abandoned.Seat);
                    break;
                default:
                    throw new ArgumentException("Tipo de mensaje desconocido: " + message.GetType().Name, nameof(message));
            }

            return w.ToArray();
        }

        /// <summary>Reconstruye un mensaje. Lanza <see cref="NetProtocolException"/> si es inválido.</summary>
        public static NetMessage Deserialize(byte[] data)
        {
            if (data == null || data.Length < 2)
            {
                throw new NetProtocolException("Mensaje vacío.");
            }

            var r = new ByteReader(data);
            int version = r.ReadByte();
            if (version != ProtocolVersion)
            {
                throw new NetProtocolException("Versión de protocolo no soportada: " + version);
            }

            NetMessage message;
            switch (r.ReadByte())
            {
                case TagSeatAssigned:
                    message = new SeatAssignedMessage(r.ReadSmall());
                    break;
                case TagUpdate:
                {
                    int count = r.ReadByte();
                    var events = new List<GameEvent>(count);
                    for (int i = 0; i < count; i++)
                    {
                        events.Add(ReadEvent(r));
                    }

                    message = new UpdateMessage(events, ReadView(r));
                    break;
                }

                case TagPlayCard:
                    message = new PlayCardMessage(ReadCommand(r));
                    break;
                case TagRejected:
                {
                    int error = r.ReadByte();
                    if (!Enum.IsDefined(typeof(CommandError), error))
                    {
                        throw new NetProtocolException("Código de error desconocido.");
                    }

                    message = new RejectedMessage((CommandError)error);
                    break;
                }

                case TagReady:
                    message = new ReadyMessage();
                    break;
                case TagAuditCommit:
                    message = new AuditCommitMessage(ReadBytes(r));
                    break;
                case TagAuditReveal:
                {
                    ulong seed = (uint)r.ReadInt() | ((ulong)(uint)r.ReadInt() << 32);
                    byte[] salt = ReadBytes(r);
                    int count = r.ReadInt();
                    if (count < 0 || count > 2000 || salt.Length != MatchAuditLog.SaltSize)
                    {
                        throw new NetProtocolException("Registro de auditoría no válido.");
                    }

                    var commands = new List<IGameCommand>(count);
                    for (int i = 0; i < count; i++)
                    {
                        int kind = r.ReadByte();
                        if (kind == CommandPlay)
                        {
                            commands.Add(ReadCommand(r));
                        }
                        else if (kind == CommandNextRound)
                        {
                            commands.Add(new StartNextRoundCommand(r.ReadSmall()));
                        }
                        else
                        {
                            throw new NetProtocolException("Jugada de auditoría desconocida.");
                        }
                    }

                    message = new AuditRevealMessage(seed, salt, commands);
                    break;
                }

                case TagRematch:
                    message = new RematchMessage();
                    break;
                case TagRematchStart:
                    message = new RematchStartMessage();
                    break;
                case TagAbandoned:
                {
                    int seat = r.ReadSmall();
                    if (seat < 0 || seat > 3)
                    {
                        throw new NetProtocolException("Asiento no válido.");
                    }

                    message = new AbandonedMessage(seat);
                    break;
                }

                case TagLobbyHello:
                    message = new LobbyHelloMessage(ReadName(r), r.ReadInt(), r.ReadString());
                    break;
                case TagLobbyState:
                {
                    int capacity = ReadCapacity(r);
                    bool teams = r.ReadBool();
                    int preset = r.ReadByte();
                    int yourSeat = r.ReadSmall();
                    string[] names = ReadNames(r, capacity);
                    int[] ratings = ReadRatings(r, capacity);
                    string[] ids = ReadPlayerIds(r, capacity);
                    if (yourSeat < 0 || yourSeat >= capacity || names.Length > capacity || ratings.Length != names.Length
                        || ids.Length != names.Length)
                    {
                        throw new NetProtocolException("Estado de sala inconsistente.");
                    }

                    message = new LobbyStateMessage(capacity, teams, preset, yourSeat, names, ratings, ids);
                    break;
                }

                case TagLobbyStart:
                {
                    int capacity = ReadCapacity(r);
                    bool teams = r.ReadBool();
                    int preset = r.ReadByte();
                    int yourSeat = r.ReadSmall();
                    var isHuman = new bool[capacity];
                    for (int i = 0; i < capacity; i++)
                    {
                        isHuman[i] = r.ReadBool();
                    }

                    string[] names = ReadNames(r, capacity);
                    int[] ratings = ReadRatings(r, capacity);
                    string[] ids = ReadPlayerIds(r, capacity);
                    if (yourSeat < 0 || yourSeat >= capacity || names.Length != capacity || ratings.Length != capacity
                        || ids.Length != capacity || !isHuman[yourSeat] || (teams && capacity != 4))
                    {
                        throw new NetProtocolException("Inicio de partida inconsistente.");
                    }

                    message = new LobbyStartMessage(capacity, teams, preset, yourSeat, isHuman, names, ratings, ids);
                    break;
                }

                case TagLobbyRejected:
                {
                    int error = r.ReadByte();
                    if (!Enum.IsDefined(typeof(LobbyError), error))
                    {
                        throw new NetProtocolException("Motivo de rechazo desconocido.");
                    }

                    message = new LobbyRejectedMessage((LobbyError)error);
                    break;
                }

                default:
                    throw new NetProtocolException("Tipo de mensaje desconocido.");
            }

            if (r.Remaining != 0)
            {
                throw new NetProtocolException("Datos sobrantes al final del mensaje.");
            }

            return message;
        }

        // ---- Sala ----

        private static void WriteNames(ByteWriter w, IReadOnlyList<string> names)
        {
            w.WriteByte(names.Count);
            foreach (string name in names)
            {
                w.WriteString(name);
            }
        }

        private static void WriteRatings(ByteWriter w, IReadOnlyList<int> ratings)
        {
            w.WriteByte(ratings.Count);
            foreach (int rating in ratings)
            {
                w.WriteInt(rating);
            }
        }

        private static void WritePlayerIds(ByteWriter w, IReadOnlyList<string> ids)
        {
            w.WriteByte(ids.Count);
            foreach (string id in ids)
            {
                w.WriteString(id);
            }
        }

        /// <summary>Identificadores recibidos por red: solo se aceptan los válidos (el resto, vacío).</summary>
        private static string[] ReadPlayerIds(ByteReader r, int max)
        {
            int count = r.ReadByte();
            if (count > max)
            {
                throw new NetProtocolException("Demasiados identificadores.");
            }

            var ids = new string[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = PlayerIds.Sanitize(r.ReadString());
            }

            return ids;
        }

        /// <summary>ELO recibido por red: siempre dentro de un rango razonable.</summary>
        private static int[] ReadRatings(ByteReader r, int max)
        {
            int count = r.ReadByte();
            if (count > max)
            {
                throw new NetProtocolException("Demasiados niveles.");
            }

            var ratings = new int[count];
            for (int i = 0; i < count; i++)
            {
                ratings[i] = EloCalculator.Clamp(r.ReadInt());
            }

            return ratings;
        }

        /// <summary>Nombre recibido por red: se sanea siempre (un cliente no es de fiar). Vacío = sin nombre.</summary>
        private static string ReadName(ByteReader r) => PlayerNameRules.Sanitize(r.ReadString()) ?? string.Empty;

        private static string[] ReadNames(ByteReader r, int max)
        {
            int count = r.ReadByte();
            if (count > max)
            {
                throw new NetProtocolException("Demasiados nombres.");
            }

            var names = new string[count];
            for (int i = 0; i < count; i++)
            {
                names[i] = ReadName(r);
            }

            return names;
        }

        private static int ReadCapacity(ByteReader r)
        {
            int capacity = r.ReadByte();
            if (capacity < 2 || capacity > 4)
            {
                throw new NetProtocolException("Tamaño de sala no válido.");
            }

            return capacity;
        }

        // ---- Cartas ----

        private static void WriteCards(ByteWriter w, IReadOnlyList<Card> cards)
        {
            w.WriteByte(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                w.WriteByte(cards[i].Id);
            }
        }

        private static Card ReadCard(ByteReader r)
        {
            int id = r.ReadByte();
            if (!Card.IsValidId(id))
            {
                throw new NetProtocolException("Id de carta no válido: " + id);
            }

            return Card.FromId(id);
        }

        private static Card[] ReadCards(ByteReader r)
        {
            int count = r.ReadByte();
            if (count > Card.DeckSize)
            {
                throw new NetProtocolException("Demasiadas cartas.");
            }

            var cards = new Card[count];
            for (int i = 0; i < count; i++)
            {
                cards[i] = ReadCard(r);
            }

            return cards;
        }

        // ---- Comandos ----

        private static void WriteCommand(ByteWriter w, PlayCardCommand command)
        {
            w.WriteSmall(command.Seat);
            w.WriteSmall(command.CardId);
            w.WriteByte(command.CaptureIds.Count);
            for (int i = 0; i < command.CaptureIds.Count; i++)
            {
                w.WriteSmall(command.CaptureIds[i]);
            }
        }

        private static PlayCardCommand ReadCommand(ByteReader r)
        {
            int seat = r.ReadSmall();
            int cardId = r.ReadSmall();
            int count = r.ReadByte();
            if (count > Card.DeckSize)
            {
                throw new NetProtocolException("Demasiadas cartas capturadas.");
            }

            var ids = new int[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = r.ReadSmall();
            }

            // Los ids inválidos no se rechazan aquí: los detecta el motor al validar el comando.
            return new PlayCardCommand(seat, cardId, ids);
        }

        // ---- Bytes y eventos ----

        private static void WriteBytes(ByteWriter w, byte[] bytes)
        {
            w.WriteByte(bytes.Length);
            foreach (byte b in bytes)
            {
                w.WriteByte(b);
            }
        }

        private static byte[] ReadBytes(ByteReader r)
        {
            var bytes = new byte[r.ReadByte()];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)r.ReadByte();
            }

            return bytes;
        }

        /// <summary>Serializa un solo evento (para comparar eventos entre sí).</summary>
        public static byte[] SerializeEvent(GameEvent gameEvent)
        {
            var w = new ByteWriter();
            WriteEvent(w, gameEvent);
            return w.ToArray();
        }

        private static void WriteEvent(ByteWriter w, GameEvent e)
        {
            switch (e)
            {
                case RoundStartedEvent started:
                    w.WriteByte(EvRoundStarted);
                    w.WriteByte(started.RoundNumber);
                    w.WriteSmall(started.Dealer);
                    break;
                case HandDealtEvent hand:
                    w.WriteByte(EvHandDealt);
                    w.WriteSmall(hand.Seat);
                    WriteCards(w, hand.Cards);
                    break;
                case HiddenHandDealtEvent hidden:
                    w.WriteByte(EvHiddenHandDealt);
                    w.WriteSmall(hidden.Seat);
                    w.WriteByte(hidden.Count);
                    break;
                case TableDealtEvent table:
                    w.WriteByte(EvTableDealt);
                    WriteCards(w, table.Cards);
                    break;
                case DealerTableEscobaEvent dealerEscoba:
                    w.WriteByte(EvDealerTableEscoba);
                    w.WriteSmall(dealerEscoba.Seat);
                    WriteCards(w, dealerEscoba.Cards);
                    w.WriteByte(dealerEscoba.Escobas);
                    break;
                case CardPlayedEvent played:
                    w.WriteByte(EvCardPlayed);
                    w.WriteSmall(played.Seat);
                    w.WriteByte(played.Card.Id);
                    break;
                case CardsCapturedEvent captured:
                    w.WriteByte(EvCardsCaptured);
                    w.WriteSmall(captured.Seat);
                    w.WriteByte(captured.PlayedCard.Id);
                    WriteCards(w, captured.Captured);
                    w.WriteBool(captured.IsEscoba);
                    break;
                case TurnChangedEvent turn:
                    w.WriteByte(EvTurnChanged);
                    w.WriteSmall(turn.Seat);
                    break;
                case TableAwardedToLastCapturerEvent awarded:
                    w.WriteByte(EvTableAwarded);
                    w.WriteSmall(awarded.Seat);
                    WriteCards(w, awarded.Cards);
                    break;
                case RoundScoredEvent scored:
                    w.WriteByte(EvRoundScored);
                    WriteRoundScore(w, scored.Score);
                    break;
                case GameOverEvent over:
                    w.WriteByte(EvGameOver);
                    w.WriteSmall(over.WinnerSide);
                    break;
                default:
                    throw new ArgumentException("Evento desconocido: " + (e == null ? "null" : e.GetType().Name));
            }
        }

        private static GameEvent ReadEvent(ByteReader r)
        {
            switch (r.ReadByte())
            {
                case EvRoundStarted:
                {
                    int round = r.ReadByte();
                    return new RoundStartedEvent(round, r.ReadSmall());
                }

                case EvHandDealt:
                {
                    int seat = r.ReadSmall();
                    return new HandDealtEvent(seat, ReadCards(r));
                }

                case EvHiddenHandDealt:
                {
                    int seat = r.ReadSmall();
                    return new HiddenHandDealtEvent(seat, r.ReadByte());
                }

                case EvTableDealt:
                    return new TableDealtEvent(ReadCards(r));
                case EvDealerTableEscoba:
                {
                    int seat = r.ReadSmall();
                    Card[] cards = ReadCards(r);
                    return new DealerTableEscobaEvent(seat, cards, r.ReadByte());
                }

                case EvCardPlayed:
                {
                    int seat = r.ReadSmall();
                    return new CardPlayedEvent(seat, ReadCard(r));
                }

                case EvCardsCaptured:
                {
                    int seat = r.ReadSmall();
                    Card played = ReadCard(r);
                    Card[] captured = ReadCards(r);
                    return new CardsCapturedEvent(seat, played, captured, r.ReadBool());
                }

                case EvTurnChanged:
                    return new TurnChangedEvent(r.ReadSmall());
                case EvTableAwarded:
                {
                    int seat = r.ReadSmall();
                    return new TableAwardedToLastCapturerEvent(seat, ReadCards(r));
                }

                case EvRoundScored:
                    return new RoundScoredEvent(ReadRoundScore(r));
                case EvGameOver:
                    return new GameOverEvent(r.ReadSmall());
                default:
                    throw new NetProtocolException("Tipo de evento desconocido.");
            }
        }

        // ---- Puntuación ----

        private static void WriteRoundScore(ByteWriter w, RoundScore score)
        {
            w.WriteByte(score.Sides.Count);
            foreach (SideRoundScore s in score.Sides)
            {
                w.WriteByte(s.Side);
                w.WriteByte(s.CardCount);
                w.WriteByte(s.GoldCount);
                w.WriteByte(s.SevenCount);
                w.WriteBool(s.HasGoldSeven);
                WriteCards(w, s.SetentaCards ?? Array.Empty<Card>());
                w.WriteByte(s.EscobaPoints);
                w.WriteByte(s.MostCardsPoints);
                w.WriteByte(s.MostGoldsPoints);
                w.WriteByte(s.GoldSevenPoints);
                w.WriteByte(s.SetentaPoints);
                w.WriteByte(s.AllSevensBonusPoints);
                w.WriteByte(s.AllGoldsBonusPoints);
            }
        }

        private static RoundScore ReadRoundScore(ByteReader r)
        {
            int count = r.ReadByte();
            if (count > 4)
            {
                throw new NetProtocolException("Demasiados bandos.");
            }

            var sides = new List<SideRoundScore>(count);
            for (int i = 0; i < count; i++)
            {
                var s = new SideRoundScore(r.ReadByte());
                s.CardCount = r.ReadByte();
                s.GoldCount = r.ReadByte();
                s.SevenCount = r.ReadByte();
                s.HasGoldSeven = r.ReadBool();
                s.SetentaCards = ReadCards(r);
                s.EscobaPoints = r.ReadByte();
                s.MostCardsPoints = r.ReadByte();
                s.MostGoldsPoints = r.ReadByte();
                s.GoldSevenPoints = r.ReadByte();
                s.SetentaPoints = r.ReadByte();
                s.AllSevensBonusPoints = r.ReadByte();
                s.AllGoldsBonusPoints = r.ReadByte();
                sides.Add(s);
            }

            return new RoundScore(sides);
        }

        // ---- Vista ----

        private static void WriteRules(ByteWriter w, RulesConfig rules)
        {
            w.WriteByte(rules.PlayerCount);
            w.WriteBool(rules.Teams);
            w.WriteByte(rules.TargetScore);
            w.WriteBool(rules.DealerTableEscoba);
            w.WriteBool(rules.CaptureIsMandatory);
            w.WriteBool(rules.LastPlayEscobaCounts);
            w.WriteByte((int)rules.SetentaTieRule);
            w.WriteByte(rules.AllSevensBonus);
            w.WriteByte(rules.AllGoldsBonus);
            w.WriteByte(rules.HandSize);
            w.WriteByte(rules.InitialTableCards);
            w.WriteByte(rules.CaptureSum);
        }

        private static RulesConfig ReadRules(ByteReader r)
        {
            var rules = new RulesConfig();
            rules.PlayerCount = r.ReadByte();
            rules.Teams = r.ReadBool();
            rules.TargetScore = r.ReadByte();
            rules.DealerTableEscoba = r.ReadBool();
            rules.CaptureIsMandatory = r.ReadBool();
            rules.LastPlayEscobaCounts = r.ReadBool();
            int tie = r.ReadByte();
            if (!Enum.IsDefined(typeof(SetentaTieRule), tie))
            {
                throw new NetProtocolException("Regla de desempate no válida.");
            }

            rules.SetentaTieRule = (SetentaTieRule)tie;
            rules.AllSevensBonus = r.ReadByte();
            rules.AllGoldsBonus = r.ReadByte();
            rules.HandSize = r.ReadByte();
            rules.InitialTableCards = r.ReadByte();
            rules.CaptureSum = r.ReadByte();
            try
            {
                rules.Validate();
            }
            catch (ArgumentException e)
            {
                throw new NetProtocolException("Reglas no válidas: " + e.Message);
            }

            return rules;
        }

        private static void WriteView(ByteWriter w, PlayerView view)
        {
            w.WriteSmall(view.Seat);
            w.WriteSmall(view.Side);
            WriteRules(w, view.Rules);
            w.WriteByte(view.PlayerCount);
            WriteCards(w, view.Hand);
            WriteCards(w, view.Table);
            w.WriteByte(view.HandCounts.Count);
            foreach (int n in view.HandCounts)
            {
                w.WriteByte(n);
            }

            w.WriteByte(view.DeckCount);
            w.WriteByte((int)view.Phase);
            w.WriteByte(view.RoundNumber);
            w.WriteSmall(view.Dealer);
            w.WriteSmall(view.CurrentSeat);
            w.WriteSmall(view.LastCapturerSeat);
            w.WriteSmall(view.WinnerSide);
            w.WriteBool(view.LastRoundScore != null);
            if (view.LastRoundScore != null)
            {
                WriteRoundScore(w, view.LastRoundScore);
            }

            w.WriteByte(view.Sides.Count);
            foreach (SideView s in view.Sides)
            {
                WriteCards(w, s.Captured);
                w.WriteByte(s.Escobas);
                w.WriteByte(s.Score);
            }
        }

        private static PlayerView ReadView(ByteReader r)
        {
            int seat = r.ReadSmall();
            int side = r.ReadSmall();
            RulesConfig rules = ReadRules(r);
            int playerCount = r.ReadByte();
            if (playerCount != rules.PlayerCount || seat < 0 || seat >= playerCount)
            {
                throw new NetProtocolException("Vista inconsistente con las reglas.");
            }

            Card[] hand = ReadCards(r);
            Card[] table = ReadCards(r);
            int handCountsLength = r.ReadByte();
            if (handCountsLength != playerCount)
            {
                throw new NetProtocolException("Recuento de manos inconsistente.");
            }

            var handCounts = new int[handCountsLength];
            for (int i = 0; i < handCounts.Length; i++)
            {
                handCounts[i] = r.ReadByte();
            }

            int deckCount = r.ReadByte();
            int phase = r.ReadByte();
            if (!Enum.IsDefined(typeof(GamePhase), phase))
            {
                throw new NetProtocolException("Fase desconocida.");
            }

            int roundNumber = r.ReadByte();
            int dealer = r.ReadSmall();
            int currentSeat = r.ReadSmall();
            int lastCapturerSeat = r.ReadSmall();
            int winnerSide = r.ReadSmall();
            RoundScore lastRoundScore = r.ReadBool() ? ReadRoundScore(r) : null;
            int sideCount = r.ReadByte();
            if (sideCount != rules.SideCount)
            {
                throw new NetProtocolException("Número de bandos inconsistente.");
            }

            var sides = new SideView[sideCount];
            for (int i = 0; i < sideCount; i++)
            {
                Card[] captured = ReadCards(r);
                int escobas = r.ReadByte();
                sides[i] = new SideView(captured, escobas, r.ReadByte());
            }

            return new PlayerView(
                seat, side, rules, playerCount, hand, table, handCounts, deckCount, (GamePhase)phase,
                roundNumber, dealer, currentSeat, lastCapturerSeat, winnerSide, lastRoundScore, sides);
        }
    }
}
