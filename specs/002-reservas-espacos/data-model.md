# Data Model — 002 Reserva de Espaços

As convenções da 001 continuam valendo (`specs/001-mvp-cardapio-pedidos/data-model.md`):

- PK `Guid` v7;
- snake_case;
- dinheiro em `long` centavos com sufixo `Cents`;
- `DateTimeOffset` UTC;
- enums como `text` em snake_case;
- **[T]** = `ITenantOwned` com global query filter;
- FK entre entidades [T] é composta com o tenant.

Novo nesta feature: datas de calendário como `DateOnly` (`date`), calculadas no fuso do
estabelecimento (research R1).

## Diagrama

```
Establishment 1───* Space [T] 1───* Reservation [T]
                      │                 └─ FK composta (establishment_id, space_id)
                      │                    → spaces(establishment_id, id)
                      └─ soft delete (deleted_at)
```

## Space [T]

| Campo | Tipo | Regras |
|---|---|---|
| Id | Guid | PK; alternate key `(establishment_id, id)` |
| EstablishmentId | Guid | FK → Establishment |
| Name | string(80) | obrigatório; trim; 1–80 caracteres. Só espaços dá 400 `validation_failed` com `errors.name` (`ValidationException` da Application, porque o `minLength` do schema não pega) |
| Description | string(500)? | trim; vazio ou só espaços vira `null` |
| PhotoPath | string(300)? | `IImageStorage`, como `MenuItem` |
| Capacity | int | 1–500 (`invalid_capacity`) |
| PriceCents | long | 0 a 10.000.000 (`invalid_space_price`); **zero é válido** ("Sem custo") |
| IsActive | bool | inativo some da lista pública e não aceita reservas |
| Weekdays | `IReadOnlySet<DayOfWeek>` → `weekdays_mask smallint` | ao menos 1 (`invalid_weekdays`); `CHECK (weekdays_mask BETWEEN 1 AND 127)`; bit = `1 << (int)DayOfWeek` |
| CreatedAt | DateTimeOffset | |
| DeletedAt | DateTimeOffset? | *soft delete* (research R5) |

Derivados: `PhotoUrl = "/media/" + PhotoPath` e `AcceptsReservationsOn(DateOnly d) = IsActive &&
Weekdays.Contains(d.DayOfWeek)`.

Query filter: `EstablishmentId == tenant && DeletedAt == null`. As consultas públicas com
`IgnoreQueryFilters()` MUST repetir `DeletedAt == null`.

Remoção: proibida com 409 `space_has_future_reservations` se existir `Reservation` `confirmed`
com `ReservationDate >= hoje` (FR-005). Caso contrário, `DeletedAt = now`.

Alterações no espaço (nome, valor, capacidade, dias, situação) **não** tocam reservas existentes
(FR-004): a reserva tem snapshot.

## Reservation [T]

| Campo | Tipo | Regras |
|---|---|---|
| Id | Guid | PK |
| EstablishmentId | Guid | FK → Establishment |
| SpaceId | Guid | FK **composta** `(establishment_id, space_id)` → `spaces(establishment_id, id)` (Restrict) |
| PublicToken | string(43) | 32 bytes base64url; `ux_reservations_public_token` |
| Code | string(6) | alfabeto `23456789ABCDEFGHJKMNPQRSTUVWXYZ`; `ux_reservations_establishment_code` em `(establishment_id, code)` (todas as reservas) |
| ReservationDate | DateOnly | `[hoje, hoje + 60]` (`invalid_reservation_date`), em dia habilitado (`date_not_available`) |
| PartySize | int | 1..`Space.Capacity` na confirmação (`party_size_exceeds_capacity`) |
| CustomerName | string(60) | obrigatório; trim; 1–60 caracteres. Só espaços dá 400 `validation_failed` com `errors.customerName` |
| CustomerPhone | string(11) | só dígitos, 10 ou 11, sem começar com 0 (`invalid_phone`, research R8) |
| SpaceNameSnapshot | string(80) | nome do espaço na confirmação (FR-013) |
| PriceCents | long | valor do espaço na confirmação (snapshot, FR-012/FR-013) |
| Status | enum `ReservationStatus` | `confirmed` \| `cancelled` |
| PaymentTransactionId | string(100)? | `null` quando `PriceCents == 0` (research R7) |
| CreatedAt | DateTimeOffset | momento da confirmação (= pago) |
| CancelledAt | DateTimeOffset? | |
| CancellationReason | string(200)? | obrigatório ao cancelar, com trim (`cancellation_reason_required`) |
| RefundedCents | long? | `= PriceCents` se cancelada com `PriceCents > 0`; senão `null` (FR-023a) |
| xmin | uint | token de concorrência (cancelamentos concorrentes) |

### Construção

`Reservation.Confirm(space, date, today, maxDate, partySize, customerName, phone, code,
publicToken, paymentTransactionId, now)` valida, nesta ordem:

1. espaço ativo e não removido (`space_unavailable`);
2. `today <= date <= maxDate` (`invalid_reservation_date`);
3. dia da semana habilitado (`date_not_available`);
4. `1 <= partySize <= space.Capacity` (`party_size_exceeds_capacity`);
5. nome e telefone (`invalid_phone`).

Depois copia `space.Name` e `space.PriceCents` e define `Status = confirmed`. O controller valida
o formato do telefone antes do slug (research R16). O domínio repete a validação como guarda.

### Transições

```
confirmed ──Cancel(reason, now)──► cancelled
```

- `Cancel` com motivo vazio ou só espaços: `cancellation_reason_required`.
- `Cancel` em reserva `cancelled`: `reservation_already_cancelled`.
- Sem retorno de `cancelled` para `confirmed` (YAGNI).
- `Cancel` grava `CancelledAt`, `CancellationReason` (com trim, até 200 caracteres) e
  `RefundedCents`.

## Índices e constraints

| Tabela | Índice / constraint |
|---|---|
| spaces | alternate key `ak_spaces_establishment_id_id` `(establishment_id, id)`; `(establishment_id, deleted_at)`; `CHECK weekdays_mask BETWEEN 1 AND 127`; `CHECK capacity BETWEEN 1 AND 500`; `CHECK price_cents >= 0` |
| reservations | `ux_reservations_space_date_confirmed` **parcial** `(space_id, reservation_date) WHERE status = 'confirmed'` → 23505 → 409 `space_already_reserved`; `ux_reservations_establishment_code` `(establishment_id, code)` → retry; `ux_reservations_public_token` → retry; `(establishment_id, reservation_date, created_at)` para a agenda; FK composta `(establishment_id, space_id)` → `spaces` |

`UniqueConstraints` (Application) passa a mapear `ux_reservations_space_date_confirmed` para
`space_already_reserved`. Os índices de código e de token **não** são mapeados para 409: a
`ReservationService` os captura e tenta de novo (padrão do checkout, 001 R17).

## Abstrações novas e reaproveitadas

| Interface | Implementação | Camada | Observação |
|---|---|---|---|
| `IBusinessCalendar` | `BusinessCalendar` (`TimeProvider` + `TimeZoneInfo` `America/Sao_Paulo`) | Application | `Today`, `MaxReservationDate`; opções `Reservations:{TimeZone,MaxDaysAhead}` |
| `IReservationCodeGenerator` | `RandomReservationCodeGenerator` (usa `ReservationCode.Generate()`) | Application | substituível nos testes (colisão) |
| `IImageStorage` | `LocalDiskImageStorage` | Infrastructure | reaproveitada |
| `IPaymentGateway` | `FakePaymentGateway` | Infrastructure | `PaymentRequest.OrderId` vira `ReferenceId` (research R7) |
