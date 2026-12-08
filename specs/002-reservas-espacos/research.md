# Research — 002 Reserva de Espaços

Decisões da Fase 0. Não restou nenhum `NEEDS CLARIFICATION`. A arquitetura, os padrões e as
decisões da feature 001 continuam valendo (`specs/001-mvp-cardapio-pedidos/research.md`, R1–R20).
Aqui ficam só o que é novo ou o que muda.

## R1. Data da reserva e "hoje" no fuso do estabelecimento

- **Decision**:
  - A data da reserva é `DateOnly` no C#, `date` no PostgreSQL e `string` `format: date`
    (`YYYY-MM-DD`) no contrato, sem hora nem fuso.
  - "Hoje" é calculado **no servidor** por `IBusinessCalendar`
    (`EasyMenu.Application/Abstractions`), implementado por `BusinessCalendar`
    (`EasyMenu.Application/Common`):
    `DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), tz).DateTime)`.
  - `tz` vem de `Reservations:TimeZone`, padrão `America/Sao_Paulo` (ID IANA, resolvido pelo .NET
    no Windows e no Linux via ICU).
  - A janela válida é `[hoje, hoje + Reservations:MaxDaysAhead]`, padrão 60, inclusive nas duas
    pontas.
  - O endpoint público de espaços devolve `today` e `maxDate`, para o front não depender do
    relógio do aparelho.
- **Rationale**:
  - `DateOnly` elimina o erro clássico de converter meia-noite UTC em "ontem" no Brasil.
  - Usar `TimeProvider` torna a virada do dia testável com `FakeTimeProvider`: 02:59Z ainda é o
    dia anterior em São Paulo.
  - A spec fixa Brasília para todos os estabelecimentos no MVP, então não há coluna de fuso por
    estabelecimento (YAGNI). Se isso mudar, `IBusinessCalendar` passa a receber o
    estabelecimento.
- **Alternatives**: `DateTimeOffset` à meia-noite (ambíguo e sujeito a erro de fuso); calcular
  "hoje" no front (proibido pela spec, que pede o horário do estabelecimento).

## R2. Dias da semana do espaço

- **Decision**:
  - No contrato: array de `Weekday` (`sunday`…`saturday`), com `minItems: 1` e
    `uniqueItems: true`.
  - No domínio: conjunto de `DayOfWeek`.
  - No banco: `weekdays_mask smallint`, um bit por `DayOfWeek` (domingo = bit 0), com `CHECK
    (weekdays_mask BETWEEN 1 AND 127)`.
- **Rationale**: o bitmask é uma coluna só e é trivial de consultar; o contrato fica legível.
  Pelo menos um dia é exigido pela spec (FR-002).

## R3. Uma reserva confirmada por espaço e data (concorrência, FR-008/FR-014/SC-003)

- **Decision**:
  - Índice único parcial `ux_reservations_space_date_confirmed` em
    `(space_id, reservation_date) WHERE status = 'confirmed'`, com nome fixado via
    `HasDatabaseName`.
  - A `ReservationService` faz uma checagem prévia (resposta rápida) e grava. A violação 23505
    desse índice chega como `UniqueConstraintViolationException`, o mesmo padrão de R17 da 001,
    e é mapeada em `UniqueConstraints` para 409 `space_already_reserved`.
  - Reservas canceladas ficam fora do índice, então a data é liberada para nova reserva
    (FR-022).
- **Rationale**: o índice é a garantia real contra corrida; a checagem prévia só melhora a
  mensagem no caso comum.

## R4. Código da reserva e token público

- **Decision**:
  - `ReservationCode` tem 6 caracteres do mesmo alfabeto do código de retirada
    (`23456789ABCDEFGHJKMNPQRSTUVWXYZ`, sem 0/O/1/I/L), gerados com `RandomNumberGenerator`.
  - Índice único `ux_reservations_establishment_code` em `(establishment_id, code)`, sobre
    **todas** as reservas (não só as confirmadas), porque a spec pede único entre as reservas
    do estabelecimento.
  - `PublicToken` segue o padrão de pedidos: 43 caracteres base64url, com índice único
    `ux_reservations_public_token`.
  - Uma violação de código ou de token gera outro valor e tenta de novo, até 5 vezes, como no
    checkout. O gerador fica atrás de `IReservationCodeGenerator`, substituível nos testes.

## R5. Espaço removido: *soft delete* e FK composta de tenant

- **Decision**:
  - `Space` tem `DeletedAt`, e remover um espaço é *soft delete*.
  - O global query filter de `Space` passa a ser `tenant && DeletedAt == null`.
  - As consultas públicas, que usam `IgnoreQueryFilters()`, MUST filtrar `DeletedAt == null`
    explicitamente.
  - `reservations(establishment_id, space_id)` tem FK **composta** para a alternate key
    `spaces(establishment_id, id)`, seguindo a regra de FK de tenant do data-model da 001
    (revisão US1).
  - Remover dá 409 `space_has_future_reservations` quando há reserva `confirmed` com
    `reservation_date >= hoje` (FR-005).
- **Rationale**:
  - A spec permite remover espaços com reservas passadas e manter essas reservas com snapshot
    (FR-013).
  - Com *soft delete*, a FK continua válida e o banco garante que a reserva aponta para um
    espaço do **mesmo** estabelecimento.
  - É diferente de `OrderItem.MenuItemId`, que não tem FK: lá a remoção é física.
- **Alternatives**: remoção física sem FK (perde a garantia de tenant no banco); FK com
  `ON DELETE SET NULL` (deixaria `space_id` nulo e quebraria o índice parcial de R3).

## R6. Foto do espaço

- **Decision**: reaproveitar `IImageStorage`, `ImageFormat` (magic bytes JPEG/PNG/WebP), o limite
  de 5 MB com 413 `image_too_large` e o caminho `/media/{establishmentId}/{guid}.ext` (001 R4).
  Os endpoints são `PUT/DELETE /api/spaces/{id}/photo`, espelhando os de item do cardápio.
  Remover o espaço (*soft delete*) **não** apaga a foto em disco no MVP, porque reservas antigas
  não mostram a foto e o espaço pode ser auditado. A limpeza fica no backlog.

## R7. Pagamento simulado da reserva e estorno no cancelamento

- **Decision**:
  - Reaproveitar `IPaymentGateway`/`FakePaymentGateway`. `PaymentRequest(EstablishmentId,
    OrderId, AmountCents)` passa a ser `PaymentRequest(EstablishmentId, ReferenceId,
    AmountCents)`, um refactor sem mudança de comportamento no checkout. Se a T139 da 001
    (pós-MVP) for feita depois, ela parte desse nome.
  - **Valor zero não chama o gateway**: a reserva nasce `confirmed`, com
    `PaymentTransactionId = null`. Valor maior que zero chama `ChargeAsync`, e uma recusa dá 402
    `payment_declined`, como no checkout.
  - O cancelamento pelo Dono **não chama o gateway** (estorno simulado, FR-023a): grava
    `RefundedCents = PriceCents` quando `PriceCents > 0` e `null` caso contrário.
- **Rationale**: gateways reais recusam cobrança de zero. O estorno simulado é só um registro, e
  `IPaymentGateway.RefundAsync` (001 T139) poderá substituí-lo quando existir pagamento real.

## R8. Telefone do consumidor (LGPD, FR-010a/FR-010b)

- **Decision**:
  - Normalização no domínio (`BrazilianPhone.Normalize`):
    - aceita dígitos, espaços, `(`, `)`, `-` e `.`; qualquer outro caractere (letras, `+`) dá
      `invalid_phone`;
    - descarta a pontuação e exige 10 ou 11 dígitos, sem começar com `0` (o DDD vai de 11 a 99).
  - Armazena só os dígitos (`customer_phone varchar(11)`).
  - O telefone completo sai **apenas** na API do Dono (`AdminReservation.customerPhone`).
  - A página pública devolve só `customerPhoneLast4`, e o front exibe `•••• 4321`. Nenhum outro
    endpoint público, nem a Cozinha, recebe o telefone.
  - A anonimização após a data fica como pendência de LGPD (backlog na `tasks.md`).
- **Rationale**: é a menor superfície de exposição que atende a spec, porque o servidor nunca
  envia o número completo ao consumidor.

## R9. Rate limit dos endpoints anônimos

- **Decision**:
  - Nova política `reservation`, em janela fixa por IP (`RateLimiting:Reservation`, padrão
    10/60), em `POST /api/public/establishments/{slug}/reservations`, com 429 `rate_limited` e
    `Retry-After` (001 R14).
  - Os GETs públicos (lista de espaços, disponibilidade e página da reserva) não têm limite, como
    os GETs públicos da 001.
  - O `ForwardedHeaders` (001 T112/T113) vale também para a partição por IP.
  - A factory de testes ganha `RateLimiting:Reservation` com limite alto, e `WithRateLimits(n)`
    passa a incluir a nova política.

## R10. Disponibilidade de datas (FR-009)

- **Decision**: `GET /api/public/establishments/{slug}/spaces/{spaceId}/availability` devolve
  `availableDates`: as datas da janela de R1 cujo dia da semana está habilitado e que não têm
  reserva `confirmed`. É uma consulta só, que traz as datas reservadas da janela e subtrai em
  memória (no máximo 61 datas). Espaço inexistente, inativo, removido ou de outro
  estabelecimento dá 404 `not_found`.
  O front mostra as datas disponíveis num `<select>` com rótulos pt-BR ("sex., 12/12"), porque o
  `<input type="date">` nativo não permite desabilitar datas específicas.
  O `POST` revalida tudo: a disponibilidade é só orientativa (FR-009, SC-004).

## R11. Histórico do aparelho com reservas (FR-018)

- **Decision**: estender o `OrderHistoryStore` da 001, mantendo a chave `easymenu.orders` no
  `localStorage` para não perder o histórico existente.
  - As entradas ganham `kind: 'order' | 'reservation'`. Entradas antigas, sem `kind`, são lidas
    como `order`.
  - Uma reserva guarda `publicToken`, `slug`, `reservationCode`, `spaceName`, `date` e
    `createdAt`.
  - O limite é de 10 entradas no total, como antes.
  - `lastForSlug` continua devolvendo só pedidos, preservando o comportamento da 001, e entra
    `entriesForSlug(slug)`.
  - O cardápio público ganha o bloco **"No seu aparelho"**, que lista os pedidos (código e link) e
    as reservas daquele slug. Para as reservas, mostra espaço, data e **status atual**, buscado
    em `GET /api/public/reservations/{publicToken}` quando o bloco abre (no máximo 10).
- **Rationale**: a spec pede o status no histórico (US3-2), e um status guardado ficaria velho
  após um cancelamento.

## R12. Navegação

- **Decision**:
  - Rotas públicas: `/m/:slug/reservar` (lista de espaços, escolha da data e formulário) e
    `/reserva/:publicToken` (página da reserva).
  - Admin: novas abas **Espaços** (`/admin/espacos`) e **Reservas** (`/admin/reservas`). Com
    elas o shell passa a ter 8 abas, que MUST continuar cabendo em 360 px (FR-039 da 001, SC-007).
    O E2E `admin-tabs-360.spec.ts` é atualizado.
  - O cardápio público mostra "Reservar espaço" quando `GET …/spaces` devolve pelo menos um
    espaço (FR-006). É uma chamada a mais, escolhida para **não alterar** o schema `PublicMenu`
    da 001, que está implementado e congelado pelo teste de contrato.

## R13. Contrato da 002 com `x-pending` e `x-feature`

- **Decision**:
  - As 13 operações novas levam `x-pending: true` **e** `x-feature: 002-reservas-espacos`.
  - O teste de fechamento da 001 (T090, `Contract_has_no_pending_operations`) passa a aceitar
    `x-pending` só em operações cujo `x-feature` está na allowlist `FeaturesInProgress` do
    teste. A allowlist é validada contra `specs/{feature}/`.
  - O Testador Back commitou esse ajuste **antes** do contrato (T005).
  - A última task da 002 esvazia a allowlist e reativa a checagem completa.
  - O Dev Back continua removendo só o `x-pending` da operação que implementa; o `x-feature`
    fica como documentação.

## R14. Códigos de erro novos e a ordem de entrada

- **Decision**: 13 códigos novos no `ErrorCode`.

  | Status | Códigos |
  |---|---|
  | 400 | `invalid_capacity`, `invalid_weekdays`, `invalid_space_price`, `invalid_reservation_date`, `party_size_exceeds_capacity`, `invalid_phone`, `cancellation_reason_required` |
  | 404 | `reservation_not_found` |
  | 409 | `space_has_future_reservations`, `space_unavailable`, `date_not_available`, `space_already_reserved`, `reservation_already_cancelled` |

  Os três de cadastro (`invalid_capacity`, `invalid_weekdays`, `invalid_space_price`) são
  guardas do domínio. A API normalmente devolve `validation_failed` antes deles, pelas
  validações do schema.
- **Consequência**: o commit do contrato deixa vermelhos o build do front
  (`Record<ErrorCode, string>` em `problem.ts`) e o `OpenApiContractTests`, porque o enum de
  `code` aparece em todas as operações implementadas. Por isso a Phase 1 da `tasks.md` começa com
  dois pares curtos em **sequência imediata**: mensagens no front (T001→T002) e códigos no
  `ErrorCodes` + mapeamento de status no back (T003→T004).
- **Por que um código para a mensagem de 400 do preço**: o `invalid_price` da 001 diz "maior que
  zero", e o espaço aceita zero.

## R15. Cozinha e isolamento

- **Decision**: todos os endpoints de espaços e reservas do Dono usam a policy `OwnerOnly`, e a
  Cozinha recebe 403 `forbidden` (FR-025). O isolamento segue a 001: query filter, interceptor e
  404 em acesso cruzado, mais a FK composta de R5. A varredura `CrossTenantSweepTests` (001
  T089) é estendida às operações novas.

## R16. Ordem das validações do `POST` de reserva

A primeira que falhar define a resposta (está também na `description` da operação no contrato):

1. schema: `validation_failed` (campos ausentes, `partySize < 1`, nome vazio ou com mais de 60
   caracteres depois do trim);
2. telefone: 400 `invalid_phone`;
3. slug: 404 `establishment_not_found`;
4. espaço inexistente, removido, inativo ou de outro estabelecimento: 409 `space_unavailable`;
5. data fora da janela: 400 `invalid_reservation_date`;
6. dia da semana desabilitado: 409 `date_not_available`;
7. `partySize` acima da capacidade: 400 `party_size_exceeds_capacity`;
8. já reservado (checagem prévia ou índice): 409 `space_already_reserved`;
9. pagamento recusado: 402 `payment_declined`;
10. sucesso: 201.

## R17. Riscos aceitos e backlog

- **Anonimização do telefone** após a data da reserva: pendência de LGPD (spec, Assumptions).
  Backlog BL-03.
- **Fotos de espaços removidos** ficam em disco. Backlog BL-04, junto com a troca para S3/R2.
- **Fuso fixo de Brasília**: se houver estabelecimentos em outros fusos, `IBusinessCalendar`
  passa a receber o estabelecimento.
