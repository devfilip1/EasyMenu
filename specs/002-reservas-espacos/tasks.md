---

description: "Tasks da feature 002: reserva de espaços"
---

# Tasks: Reserva de Espaços

**Input**: Documentos de design em `/specs/002-reservas-espacos/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md),
[data-model.md](data-model.md), [contracts/README.md](contracts/README.md) →
`/contracts/openapi.yaml` (operações `x-feature: 002-reservas-espacos`).

**Tests**: OBRIGATÓRIOS (constituição I). Toda `[IMPL-*]` depende de uma `[TEST-*]` anterior.

## Formato: `- [ ] T### [P?] [US?] [PAPEL] Descrição (depende de: …)`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente).
- **[US1..US4]**: user story da spec 002. Setup, Foundational e Polish não têm story.
- **Papel**:
  - `[TEST-BACK]` Testador Back e `[TEST-FRONT]` Testador Front: commitam `test:` com a suíte
    vermelha.
  - `[IMPL-BACK]` Dev Back e `[IMPL-FRONT]` Dev Front: deixam os testes verdes sem editar testes.
- Os IDs são próprios deste arquivo (T001 da 002 ≠ T001 da 001). Para citar a 001, use
  "001 T###".

## Regras para todos os agentes

Valem **todas** as convenções de `specs/001-mvp-cardapio-pedidos/tasks.md`:

- contrato exato;
- `ApiDriver`;
- isolamento e papel por endpoint;
- client gerado no front;
- dinheiro em centavos com `BrlPipe`;
- **IMPL nunca edita teste**;
- **padrão de acessibilidade de formulários**;
- dono do `ci.yml`.

Específicas da 002:

- **`x-pending` + `x-feature`**:
  - as 13 operações da 002 têm `x-pending: true` e `x-feature: 002-reservas-espacos`;
  - o Dev Back remove **só** o `x-pending` da operação que a sua task implementa, no mesmo
    commit, e o `x-feature` fica;
  - o teste `Contract_has_no_pending_operations_outside_features_in_progress` aceita pendências
    só de features da allowlist `FeaturesInProgress`, esvaziada em T049.
- **Datas**:
  - "hoje" e a janela de 60 dias vêm sempre do servidor (`IBusinessCalendar`, research R1);
  - o front nunca calcula "hoje" com o relógio do aparelho: usa `today`/`maxDate` de
    `GET …/spaces` e as datas de `availability`;
  - nos testes de back, a virada do dia é controlada por `Factory.Clock` (`FakeTimeProvider`),
    com casos explícitos em 02:59Z (ainda o dia anterior em São Paulo) e 03:00Z.
- **Telefone**: só o Dono recebe o número completo. Testes de páginas públicas MUST verificar
  que o JSON não contém o telefone completo (FR-010b).
- **Rate limit**: a factory de testes ganha `RateLimiting:Reservation` alto, e
  `WithRateLimits(n)` inclui a política `reservation`.

---

## Phase 1: Setup — códigos de erro novos (sequência IMEDIATA após o commit do contrato)

**Purpose**: o commit do contrato adiciona 13 códigos ao `ErrorCode`. Isso deixa vermelhos o
build do front (`Record<ErrorCode, string>`) e o `OpenApiContractTests` (enum de `code` em todas
as operações implementadas), e só esses dois pares restauram tudo (research R14).

- [X] T001 [P] [TEST-FRONT] Ampliar `frontend/src/app/core/errors/problem.spec.ts` com as mensagens pt-BR dos códigos novos (depende de: contrato `x-feature 002`). O `it.each(ERROR_CODE)` já exige mensagem para todo código; acrescentar as asserções de texto exato:
  - `invalid_capacity`: "A capacidade deve ser de 1 a 500 pessoas.";
  - `invalid_weekdays`: "Escolha ao menos um dia da semana.";
  - `invalid_space_price`: "Informe um valor igual ou maior que zero.";
  - `space_has_future_reservations`: "Este espaço tem reservas confirmadas a partir de hoje. Desative-o ou cancele as reservas antes de remover.";
  - `space_unavailable`: "Este espaço não está disponível para reserva.";
  - `date_not_available`: "Este espaço não aceita reservas nesse dia da semana.";
  - `invalid_reservation_date`: "Escolha uma data entre hoje e os próximos 60 dias.";
  - `party_size_exceeds_capacity`: "O número de pessoas passa da capacidade do espaço.";
  - `invalid_phone`: "Informe um telefone com DDD (10 ou 11 dígitos).";
  - `space_already_reserved`: "Este espaço já está reservado nesta data. Escolha outra data ou outro espaço.";
  - `reservation_not_found`: "Reserva não encontrada.";
  - `reservation_already_cancelled`: "Esta reserva já está cancelada.";
  - `cancellation_reason_required`: "Informe o motivo do cancelamento.".
- [X] T002 [IMPL-FRONT] As 13 mensagens em `frontend/src/app/core/errors/problem.ts` (depende de: T001). T001 verde, e `npm test` e `npm run build` verdes.
- [X] T003 [P] [TEST-BACK] Ampliar `backend/tests/EasyMenu.IntegrationTests/Infrastructure/ErrorHandlingTests.cs` (`Domain_error_codes_map_to_the_contract_status`) com os status dos 13 códigos (depende de: contrato `x-feature 002`):
  - 400: `invalid_capacity`, `invalid_weekdays`, `invalid_space_price`, `invalid_reservation_date`, `party_size_exceeds_capacity`, `invalid_phone`, `cancellation_reason_required`;
  - 404: `reservation_not_found`;
  - 409: `space_has_future_reservations`, `space_unavailable`, `date_not_available`, `space_already_reserved`, `reservation_already_cancelled`.
- [X] T004 [IMPL-BACK] Os 13 códigos em `backend/src/EasyMenu.Application/Common/ErrorCodes.cs` (e, portanto, no enum de `code` do OpenAPI gerado) e o mapeamento de status em `backend/src/EasyMenu.Api/ErrorHandling/ProblemDetailsExceptionHandler.cs` (depende de: T003). T003 e `OpenApiContractTests.Exposed_api_conforms_to_the_contract` verdes, com a suíte inteira verde.
- [X] T005 [TEST-BACK] Regra `x-feature`/`FeaturesInProgress` no teste de pendências do contrato, feita **antes** do commit do contrato: `backend/tests/EasyMenu.IntegrationTests/Contract/OpenApiContractTests.cs` (`Contract_has_no_pending_operations_outside_features_in_progress`), mais 9 testes do comparador. Commit `b3c3e52`.

**Checkpoint**: suíte back e front verdes com o contrato da 002 (só com `x-pending` permitidos).

---

## Phase 2: Foundational (bloqueia todas as stories)

### Backend

- [X] T006 [P] [TEST-BACK] `backend/tests/EasyMenu.UnitTests/Application/BusinessCalendarTests.cs`, com `FakeTimeProvider` e as opções `Reservations:TimeZone=America/Sao_Paulo` e `MaxDaysAhead=60`:
  - `Today` em `2026-12-09T02:59:00Z` é `2026-12-08`, e em `03:00:00Z` é `2026-12-09`;
  - `MaxReservationDate = Today + 60`;
  - `IsWithinWindow(d)` é verdadeiro em `Today` e em `Today + 60`, e falso em `Today - 1` e em `Today + 61`;
  - fuso inválido na configuração falha na construção com mensagem clara.
- [X] T007 [IMPL-BACK] (depende de: T006). T006 verde.
  - `backend/src/EasyMenu.Application/Abstractions/IBusinessCalendar.cs`;
  - `backend/src/EasyMenu.Application/Common/{BusinessCalendar.cs,ReservationOptions.cs}`;
  - registro em `AddApplication`;
  - `Reservations` em `appsettings.json`.
- [X] T008 [P] [TEST-BACK] Testes de domínio em `backend/tests/EasyMenu.UnitTests/Domain/Reservations/{SpaceTests.cs,ReservationTests.cs,ReservationCodeTests.cs,BrazilianPhoneTests.cs}`:
  - **Space**: nome com trim e 1–80 caracteres; descrição com trim (vazio vira `null`, máximo 500); capacidade 1–500 (`invalid_capacity`); preço de 0 a 10.000.000 (`invalid_space_price`, zero aceito); dias vazios dão `invalid_weekdays`; `AcceptsReservationsOn(date)` respeita `IsActive` e o dia da semana; `Delete(now)` grava `DeletedAt`; o mapeamento do bitmask é ida e volta para todos os dias.
  - **Reservation.Confirm**: valida na ordem do data-model (`space_unavailable` para inativo ou removido; `invalid_reservation_date`; `date_not_available`; `party_size_exceeds_capacity`; `invalid_phone`); guarda o snapshot de nome e valor; cria com `Status = confirmed`.
  - **Cancel**: com motivo grava `CancelledAt`, motivo com trim e `RefundedCents = PriceCents` quando `> 0` (e `null` quando zero); motivo vazio ou só espaços dá `cancellation_reason_required`; já cancelada dá `reservation_already_cancelled`.
  - **ReservationCode.Generate()**: casa com `^[2-9A-HJKMNP-Z]{6}$` em 10.000 amostras.
  - **BrazilianPhone.Normalize**: `"(11) 98765-4321"` vira `"11987654321"`; `"1133334444"` é aceito; 9 e 12 dígitos, letras, `+55…` e `"01987654321"` dão `invalid_phone`; `Last4`.
- [X] T009 [IMPL-BACK] `backend/src/EasyMenu.Domain/Reservations/{Space.cs,Weekdays.cs,Reservation.cs,ReservationStatus.cs,ReservationCode.cs,BrazilianPhone.cs}` (depende de: T008). T008 verde.
- [X] T010 [TEST-BACK] Persistência em `backend/tests/EasyMenu.IntegrationTests/Persistence/ReservationSchemaTests.cs`, com SQL direto (`ExecuteSqlRawAsync`) e estabelecimentos A e B (depende de: T009):
  - uma reserva com `establishment_id` de B apontando para um espaço de A lança 23503 (FK composta);
  - duas reservas `confirmed` do mesmo espaço e data lançam 23505 com `ConstraintName == "ux_reservations_space_date_confirmed"`, e uma `cancelled` + uma `confirmed` na mesma data são aceitas;
  - código repetido no mesmo estabelecimento dá 23505 em `ux_reservations_establishment_code`, e o mesmo código em outro estabelecimento é aceito;
  - `weekdays_mask = 0` ou `128` viola o CHECK (23514);
  - um espaço com `deleted_at` preenchido não aparece via `AppDbContext` com tenant;
  - via `AppDbContext`, `UniqueConstraintViolationException` do índice parcial é traduzida em `ConflictException("space_already_reserved")` pelo mapeamento de `UniqueConstraints`.
- [X] T011 [IMPL-BACK] Persistência (depende de: T009, T010). T010 verde e a suíte da 001 inteira verde.
  - `backend/src/EasyMenu.Infrastructure/Persistence/Configurations/{SpaceConfiguration.cs,ReservationConfiguration.cs}`, com alternate key, FK composta, os índices nomeados, os CHECKs, `xmin` em `Reservation` e o query filter `tenant && DeletedAt == null` em `Space`;
  - migration `AddSpacesAndReservations`;
  - `UniqueConstraints` com `ux_reservations_space_date_confirmed` → `space_already_reserved`;
  - **refactor** `PaymentRequest(EstablishmentId, OrderId, AmountCents)` → `PaymentRequest(EstablishmentId, ReferenceId, AmountCents)` em `IPaymentGateway.cs`, `CheckoutService` e `FakePaymentGateway` (sem mudança de comportamento).

### Frontend

- [X] T012 [P] [TEST-FRONT] Ampliar `frontend/src/app/core/storage/order-history.store.spec.ts` (research R11):
  - `remember({ kind: 'reservation', publicToken, slug, reservationCode, spaceName, date, createdAt })` guarda a reserva;
  - entradas antigas no `localStorage`, sem `kind`, são lidas como `order`;
  - `lastForSlug` continua devolvendo **só** pedidos;
  - `entriesForSlug(slug)` devolve pedidos e reservas, mais recentes primeiro;
  - o limite é de 10 entradas no total;
  - entrada `reservation` com campo faltando ou do tipo errado é descartada na leitura;
  - a chave continua `easymenu.orders`.
- [X] T013 [IMPL-FRONT] `frontend/src/app/core/storage/order-history.store.ts` (depende de: T012). T012 e as specs existentes que usam o store verdes.
- [X] T014 [P] [TEST-FRONT] `frontend/src/app/shared/reservations/reservation-format.spec.ts`:
  - `formatReservationDate('2026-12-11')` dá `"sex., 11/12/2026"` e `formatReservationDateShort` dá `"sex., 11/12"`, sem deslocar o dia por fuso (a string é tratada como data local);
  - `weekdayLabel('friday')` dá `"Sexta"`, e `weekdaysSummary(['friday','saturday'])` dá `"Sex e Sáb"` (todos os 7 dão `"Todos os dias"`);
  - `maskedPhone('4321')` dá `"•••• 4321"`;
  - `phoneDigits('(11) 98765-4321')` dá `"11987654321"`;
  - `isPlausiblePhone` aceita 10 ou 11 dígitos depois da limpeza, como validação de UX: o servidor é a regra.
- [X] T015 [IMPL-FRONT] `frontend/src/app/shared/reservations/reservation-format.ts` (depende de: T014). T014 verde.

**Checkpoint**: domínio, migration, calendário, histórico e utilitários prontos; suítes verdes.

---

## Phase 3: User Story 1 — Dono cadastra os espaços (P1) 🎯 MVP

**Goal**: CRUD de espaços com foto, dias da semana, valor zero e ativação.

**Independent Test**: E2E T024.

- [X] T016 [P] [US1] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/Spaces/SpacesEndpointsTests.cs` + `Infrastructure/ApiDriver.Reservations.cs` (`CreateSpaceAsync`; `InsertReservationAsync` direto no banco, para os cenários de remoção antes do POST público existir) (depende de: T011):
  - `POST` dá 201 com todos os campos, e o valor 0 é aceito;
  - `GET` lista por nome, sem os removidos e com os inativos;
  - `GET` por id;
  - `PUT` atualiza, inclusive `isActive` e `weekdays`;
  - validação 400 `validation_failed` para nome vazio, só com espaços (`"   "`, com `errors.name`) ou acima de 80, capacidade 0 ou 501, preço -1, `weekdays` vazio ou repetido, e dia inválido;
  - `DELETE` dá 204 sem reservas, ou só com reservas passadas ou canceladas, e o espaço some da lista;
  - `DELETE` com reserva `confirmed` hoje ou no futuro dá 409 `space_has_future_reservations` (usar `Factory.Clock`);
  - editar um espaço com reserva **não** altera a reserva (snapshot, lido via SQL) (FR-004);
  - Cozinha dá 403 `forbidden` e anônimo dá 401;
  - **isolamento**: B em GET, PUT ou DELETE de um espaço de A dá 404, e a lista de B não traz espaços de A.

  Operações cobertas: `GET/POST /api/spaces`, `GET/PUT/DELETE /api/spaces/{id}`.
- [X] T017 [US1] [IMPL-BACK] `backend/src/EasyMenu.Application/Reservations/SpaceService.cs` (+ DTOs) e `backend/src/EasyMenu.Api/Controllers/SpacesController.cs` (`OwnerOnly`, `ProducesResponseType` de todos os status do contrato) (depende de: T016). T016 e o contrato verdes; remover o `x-pending` das 5 operações.
- [X] T018 [P] [US1] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/Spaces/SpacePhotoTests.cs`, espelhando `Menu/MenuItemPhotoTests.cs` (depende de: T016):
  - JPEG dá 200 com `photoUrl` `/media/{establishmentId}/…`, e o arquivo é servido;
  - um novo upload substitui e apaga o arquivo anterior;
  - arquivo entre 5 e 6 MB e corpo de 7 MB dão 413 `image_too_large`;
  - texto como `image/png` dá 400 `invalid_image_type`;
  - sem `file` dá 400;
  - `DELETE /photo` dá 204 e apaga o arquivo;
  - Cozinha dá 403;
  - **isolamento**: dá 404.

  Operações cobertas: `PUT/DELETE /api/spaces/{id}/photo`.
- [X] T019 [US1] [IMPL-BACK] Endpoints de foto em `SpacesController`, reaproveitando `IImageStorage`, `ImageFormat` e o mapeamento de 413 (depende de: T017, T018). T018 verde; remover o `x-pending` das 2 operações.
- [X] T020 [P] [US1] [TEST-FRONT] `frontend/src/app/features/admin/spaces/{spaces.page.spec.ts,space-form.component.spec.ts}` (depende de: T002, T015):
  - **Lista**:
    - mostra nome, situação Ativo/Inativo, capacidade "até N pessoas", valor pelo `BrlPipe` ou "Sem custo", `weekdaysSummary` e foto ou placeholder;
    - "Remover" pede confirmação, e o 409 `space_has_future_reservations` mostra a mensagem em `role="alert"`.
  - **Formulário**, no padrão a11y:
    - campos obrigatórios com `aria-required`;
    - dias da semana como `fieldset` com `legend` "Dias que aceitam reserva" e 7 checkboxes, e nenhum marcado dá "Escolha ao menos um dia da semana." ligado ao fieldset;
    - preço com `parseBrlToCents`, aceitando `"0"` e `"0,00"`;
    - capacidade de 1 a 500;
    - `isActive` como switch/checkbox;
    - foco no primeiro inválido;
    - cria com `createSpace` e edita com `updateSpace`, enviando só os campos do `SpaceRequest`;
    - foto depois de salvar com `uploadSpacePhoto`, e 400/413 aparecem no erro do campo de arquivo;
    - "remover foto" chama `deleteSpacePhoto`.
- [X] T021 [US1] [IMPL-FRONT] `frontend/src/app/features/admin/spaces/{spaces.page.ts,space-form.component.ts}` e a rota `/admin/espacos` (depende de: T020). T020 verde.
- [X] T022 [P] [US1] [TEST-FRONT] Novas abas (depende de: T002):
  - ampliar `frontend/src/app/features/admin/admin-shell.component.spec.ts` com as abas "Espaços" (`/admin/espacos`) e "Reservas" (`/admin/reservas`), na ordem Cardápio, Espaços, Reservas, Equipe, Pedidos, Estabelecimento, Painel da cozinha, Sair;
  - ampliar `frontend/e2e/admin-tabs-360.spec.ts` para as 8 abas (a FR-039 da 001 listava 6; a regra "todas cabem sem rolagem" vale para as 8), sem rolagem horizontal da página nem do `nav` em 360, 412 e 1280 px, com cada aba inteira no viewport e ≥ 44 px.
- [X] T023 [US1] [IMPL-FRONT] Abas e rotas em `frontend/src/app/features/admin/admin-shell.component.ts` e `frontend/src/app/app.routes.ts`. `/admin/reservas` aponta para um componente vazio até T044 (depende de: T022). T022 verde.
- [X] T024 [US1] [TEST-FRONT] `frontend/e2e/us1-spaces.spec.ts` (depende de: T022). Fica verde com T017, T019, T021 e T023. Fluxo:
  - Dono cria "Camarote 1" (12 pessoas, 500,00, sexta e sábado, com foto) e "Mesa VIP" (6, 0,00, todos os dias);
  - sem nenhum dia marcado, aparece a mensagem;
  - desativa a Mesa VIP;
  - recarrega e confere;
  - a Cozinha (`loginAs`) não acessa `/admin/espacos`.

**Checkpoint US1**: T024 verde.

---

## Phase 4: User Story 2 — Consumidor reserva (P2)

**Goal**: "Reservar espaço" no cardápio público, datas disponíveis, formulário e reserva paga com
código.

**Independent Test**: E2E T035.

### Back

- [X] T025 [P] [US2] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/PublicReservations/PublicSpacesEndpointsTests.cs` (depende de: T016):
  - **Lista** `GET …/spaces`:
    - anônimo dá 200, só com espaços ativos e não removidos, ordenados por nome;
    - o JSON tem `establishment`, `today` e `maxDate` (com `Factory.Clock` em 02:59Z e 03:00Z) e **não** tem `isActive`;
    - lista vazia quando não há espaço ativo;
    - slug inexistente dá 404 `establishment_not_found`;
    - espaços de B não aparecem no slug de A.
  - **Disponibilidade** `GET …/availability`:
    - `from = today` e `to = maxDate`;
    - só datas com dia habilitado;
    - exclui a data com reserva `confirmed` e inclui a data cuja reserva foi `cancelled` (via `InsertReservationAsync`);
    - espaço inativo, removido ou de outro estabelecimento dá 404 `not_found`.

  Operações cobertas: `GET /api/public/establishments/{slug}/spaces` e `GET …/spaces/{spaceId}/availability`.
- [X] T026 [US2] [IMPL-BACK] `backend/src/EasyMenu.Application/Reservations/PublicSpaceService.cs` e `backend/src/EasyMenu.Api/Controllers/PublicSpacesController.cs` (`[AllowAnonymous]`, `IgnoreQueryFilters` + `DeletedAt == null` explícito) (depende de: T017, T025). T025 verde; remover o `x-pending` das 2 operações.
- [X] T027 [US2] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/PublicReservations/PlaceReservationTests.cs` (depende de: T025):
  - **Sucesso**:
    - 201 `PublicReservation` com `code` `^[2-9A-HJKMNP-Z]{6}$`, `publicToken` de 43 caracteres, `status=confirmed`, `priceCents` igual ao valor **atual** do espaço e `customerPhoneLast4`;
    - o JSON **não** contém o telefone completo;
    - `priceCents`/`totalCents` enviados no corpo são ignorados;
    - telefone `"(11) 98765-4321"` é aceito;
    - valor do espaço alterado pelo Dono entre a consulta de `availability` e o `POST`: a reserva registra o valor **novo** (edge case da spec).
  - **Pagamento**: valor 0 cria `confirmed` sem chamar o gateway, e valor > 0 chama `ChargeAsync` com o valor e o `ReferenceId` da reserva (gateway espião via `ConfigureTestServices`).
  - **Validação**, cada passo da ordem do contrato com o status e o `code` exatos:
    - schema: nome vazio ou só espaços, nome acima de 60, `partySize` 0 e campos ausentes dão `validation_failed`;
    - `invalid_phone`: 9 dígitos, 12 dígitos, letras, `+55…`;
    - slug inexistente dá 404;
    - espaço inativo, removido ou de outro estabelecimento dá 409 `space_unavailable`;
    - ontem e hoje + 61 dão 400 `invalid_reservation_date`;
    - hoje às 23:59 de Brasília (Clock 02:59Z do dia seguinte UTC) é aceito;
    - dia desabilitado dá 409 `date_not_available`;
    - `partySize` acima da capacidade dá 400 `party_size_exceeds_capacity`;
    - mesma data já reservada dá 409 `space_already_reserved`.
  - **Concorrência**: 10 rodadas de 2 `POST` simultâneos para o mesmo espaço e data dão exatamente um 201 e um 409 `space_already_reserved` por rodada, nunca 500.
  - Reserva cancelada libera a data, e um novo `POST` dá 201.
  - **Colisão de código**: com `IReservationCodeGenerator` substituído por um gerador roteirizado que repete um código existente, a reserva é criada com o próximo código.
  - **Rate limit**: com `WithRateLimits(2)`, o 3º `POST` dá 429 `rate_limited` com `Retry-After`. Ampliar `EasyMenuApiFactory` com `RateLimiting:Reservation` alto e incluir a política em `WithRateLimits`.

  Operação coberta: `POST /api/public/establishments/{slug}/reservations`.
- [X] T028 [US2] [IMPL-BACK] Reserva pelo consumidor (depende de: T011, T026, T027). T027 verde; remover o `x-pending` da operação.
  - `backend/src/EasyMenu.Application/Abstractions/IReservationCodeGenerator.cs`;
  - `backend/src/EasyMenu.Application/Reservations/{ReservationService.cs,RandomReservationCodeGenerator.cs,ReservationMappings.cs}`, com a ordem de validação de research R16, a checagem prévia + índice e o retry de código/token até 5 vezes;
  - `backend/src/EasyMenu.Api/Controllers/PublicReservationsController.cs` (`POST`, `[AllowAnonymous]`, `[EnableRateLimiting("reservation")]`);
  - política `reservation` em `RateLimitingSetup.cs` + `appsettings.json` (`RateLimiting:Reservation` 10/60).
- [X] T029 [US2] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/PublicReservations/PublicReservationEndpointTests.cs` (depende de: T027):
  - `GET /api/public/reservations/{publicToken}` traz todos os campos do schema, com `customerPhoneLast4` e **sem** o telefone completo;
  - **snapshot**: depois de renomear, mudar o valor e remover o espaço, a página mantém o nome e o valor (SC-005);
  - token inventado e o `code` usado como token dão 404 `reservation_not_found`.

  Operação coberta: `GET /api/public/reservations/{publicToken}`. É usada também pela US3.
- [X] T030 [US2] [IMPL-BACK] `GET` em `PublicReservationsController` (`IgnoreQueryFilters` por token) (depende de: T028, T029). T029 verde; remover o `x-pending`.

### Front

- [X] T031 [P] [US2] [TEST-FRONT] Ampliar `frontend/src/app/features/public-menu/public-menu.page.spec.ts` (depende de: T002):
  - o link "Reservar espaço" para `/m/{slug}/reservar` aparece só quando `getPublicSpaces` devolve ao menos um espaço;
  - lista vazia ou erro na chamada oculta o link, sem quebrar o cardápio;
  - a chamada não bloqueia a renderização do cardápio.
- [X] T032 [US2] [IMPL-FRONT] Link em `frontend/src/app/features/public-menu/public-menu.page.ts` (depende de: T031). T031 verde.
- [X] T033 [P] [US2] [TEST-FRONT] `frontend/src/app/features/reservations/reserve.page.spec.ts` (rota `/m/:slug/reservar`) (depende de: T013, T015):
  - **Lista de espaços**: nome, descrição, foto ou placeholder, "até N pessoas" e valor pelo `BrlPipe` ou "Sem custo"; 404 mostra "Estabelecimento não encontrado"; lista vazia mostra "Nenhum espaço disponível para reserva no momento".
  - **Escolha do espaço e da data**:
    - escolher um espaço chama `getSpaceAvailability` e mostra um `<select>` de datas rotulado "Data", com as opções de `formatReservationDateShort`;
    - sem datas disponíveis, aparece a mensagem;
    - trocar de espaço limpa a data.
  - **Formulário**, no padrão a11y:
    - pessoas de 1 até a capacidade do espaço, nome obrigatório até 60 e telefone obrigatório;
    - texto fixo ligado ao telefone por `aria-describedby`: "Usado só para o estabelecimento falar com você sobre a reserva.";
    - erros de campo e foco no primeiro inválido.
  - **Envio**:
    - chama `placeReservation` só com `spaceId`, `date`, `partySize`, `customerName` e `customerPhone`;
    - botão desabilitado durante o envio;
    - 201 grava no `OrderHistoryStore` uma entrada `kind: 'reservation'` e navega para `/reserva/{publicToken}`;
    - 409 `space_already_reserved`, `date_not_available` ou `space_unavailable` mostra a mensagem em `role="alert"`, recarrega a lista e a disponibilidade e limpa a data;
    - 400 `invalid_phone`, `party_size_exceeds_capacity` ou `invalid_reservation_date` aparece no erro do campo correspondente;
    - 429 mostra a mensagem de `rate_limited`.
- [X] T034 [US2] [IMPL-FRONT] `frontend/src/app/features/reservations/reserve.page.ts` e a rota `/m/:slug/reservar` (depende de: T033). T033 verde.
- [X] T035 [US2] [TEST-FRONT] `frontend/e2e/us2-reservation.spec.ts` + helpers em `frontend/e2e/support/api.ts` (`createSpace`, `placeReservation`) (depende de: T024). Fica verde com T028, T032 e T034. Fluxo:
  - semear os espaços;
  - abrir `/m/{slug}` anônimo e ver "Reservar espaço";
  - reservar o Camarote 1 numa sexta disponível com 4 pessoas, nome e `(11) 98765-4321`;
  - cai em `/reserva/…` com o código de 6 caracteres;
  - numa segunda aba, a mesma data não aparece mais;
  - com a página aberta, reservar a data via API e confirmar mostra "Este espaço já está reservado nesta data…";
  - sem espaços ativos, o link some.

**Checkpoint US2**: T035 verde.

---

## Phase 5: User Story 3 — Consumidor acompanha a reserva (P3)

**Goal**: página da reserva com status, telefone mascarado e cancelamento visível, e histórico
do aparelho.

**Independent Test**: E2E T040.

- [X] T036 [P] [US3] [TEST-FRONT] `frontend/src/app/features/reservations/reservation.page.spec.ts` (rota `/reserva/:publicToken`) (depende de: T013, T015):
  - **Dados**: carrega `getPublicReservation`; mostra o código em destaque, estabelecimento, espaço, data (`formatReservationDate`), pessoas, nome, valor (`BrlPipe` ou "Sem custo") e telefone `•••• {last4}`.
  - **Status**: em `role="status"`. `confirmed` mostra "Confirmada". `cancelled` com `refundedCents` mostra "Cancelada — valor estornado" com o valor; com valor zero, só "Cancelada". Nos dois casos, o motivo é exibido.
  - **Sem ação de alterar**: não há botão de cancelar nem de alterar; aparece o texto "Para desistir ou mudar a data, fale com o estabelecimento.".
  - 404 mostra "Reserva não encontrada".
  - Abrir a página grava ou atualiza a entrada `kind: 'reservation'` no `OrderHistoryStore`.
  - Nome com `<script>` aparece como texto.
- [X] T037 [US3] [IMPL-FRONT] `frontend/src/app/features/reservations/reservation.page.ts` e a rota `/reserva/:publicToken` (depende de: T036). T036 verde.
- [X] T038 [P] [US3] [TEST-FRONT] `frontend/src/app/features/public-menu/device-history.component.spec.ts` e ampliação de `public-menu.page.spec.ts` (depende de: T013, T015):
  - o bloco "No seu aparelho" mostra `entriesForSlug(slug)`:
    - pedido com o código e link para `/pedido/{token}`;
    - reserva com espaço, data e **status atual** (busca `getPublicReservation` para cada reserva ao abrir; "Confirmada"/"Cancelada") e link para `/reserva/{token}`;
  - uma falha na busca de status mostra a entrada sem status, sem quebrar o bloco;
  - sem entradas, o bloco não aparece;
  - o link "Acompanhar meu pedido" da 001 continua.
- [X] T039 [US3] [IMPL-FRONT] `frontend/src/app/features/public-menu/device-history.component.ts` e uso em `public-menu.page.ts` (depende de: T032, T038). T038 verde.
- [X] T040 [US3] [TEST-FRONT] `frontend/e2e/us3-reservation-page.spec.ts` (depende de: T035). Fica verde com T030, T037 e T039. Fluxo:
  - reservar;
  - a página mostra "Confirmada" e `•••• 4321`;
  - noutra página do mesmo contexto, `/m/{slug}` mostra a reserva em "No seu aparelho" e o link abre a página;
  - o Dono cancela via API com o motivo "Evento fechado";
  - ao recarregar, a página mostra "Cancelada — valor estornado", R$ 500,00 e o motivo;
  - `/reserva/{código}` mostra "Reserva não encontrada".

**Checkpoint US3**: T040 verde.

---

## Phase 6: User Story 4 — Agenda e cancelamento do Dono (P4)

**Goal**: agenda por data com filtros e cancelamento com motivo, que libera a data.

**Independent Test**: E2E T045.

- [X] T041 [P] [US4] [TEST-BACK] `backend/tests/EasyMenu.IntegrationTests/Reservations/ReservationsAdminEndpointsTests.cs` (depende de: T027):
  - **Agenda** `GET /api/reservations`:
    - sem `from`, começa em hoje (`Factory.Clock`) e esconde as passadas;
    - ordem por `date` e `createdAt` crescentes;
    - filtros `from`/`to` (incluindo datas passadas), `spaceId` e `status`;
    - `to < from` dá 400 `validation_failed`, e `pageSize` 201 dá 400;
    - paginação com `totalCount`;
    - `customerPhone` completo, só dígitos;
    - Cozinha dá 403 e anônimo dá 401;
    - **isolamento**: a lista de B não traz reservas de A.
  - **Cancelamento** `PUT …/cancel`:
    - 200 com `status=cancelled`, `refundedCents = priceCents` (500,00) e motivo com trim;
    - em reserva de valor zero, `refundedCents` é `null`;
    - motivo `""` ou `"   "` dá 400 `cancellation_reason_required`;
    - sem corpo ou sem `reason` dá 400 `validation_failed`, e `reason` com 201 caracteres também;
    - já cancelada dá 409 `reservation_already_cancelled`;
    - dois cancelamentos simultâneos dão um 200 e um 409;
    - depois de cancelar, a `availability` volta a incluir a data, e um novo `POST` público na mesma data dá 201;
    - **isolamento**: B cancelando uma reserva de A dá 404.

  Operações cobertas: `GET /api/reservations` e `PUT /api/reservations/{reservationId}/cancel`.
- [X] T042 [US4] [IMPL-BACK] `backend/src/EasyMenu.Application/Reservations/ReservationAdminService.cs` e `backend/src/EasyMenu.Api/Controllers/ReservationsController.cs` (`OwnerOnly`; retry de concorrência no cancelamento, como o `KitchenService`) (depende de: T028, T041). T041 verde; remover o `x-pending` das 2 operações.
- [X] T043 [P] [US4] [TEST-FRONT] `frontend/src/app/features/admin/reservations/{agenda.page.spec.ts,cancel-reservation-dialog.component.spec.ts}` (depende de: T002, T015):
  - **Agenda**:
    - ao abrir, chama `listReservations` sem `from` (o servidor usa hoje);
    - agrupa por `date` em cabeçalhos ("sex., 11/12/2026"), em ordem crescente;
    - cada linha mostra código, espaço, pessoas, nome, telefone completo (link `tel:`) e valor;
    - status: "Confirmada", "Cancelada — valor estornado" ou "Cancelada", com o motivo.
  - **Filtros**: período (`from`/`to` com `input type="date"` rotulados), espaço (select de `listSpaces`) e status; chamam `listReservations` com os parâmetros; há paginação.
  - **Cancelar**:
    - diálogo acessível (`role="dialog"`, `aria-modal`, foco inicial no motivo, Esc fecha, foco volta ao botão de origem);
    - motivo obrigatório até 200 caracteres, no padrão a11y;
    - 400 `cancellation_reason_required` aparece no erro do campo;
    - 409 `reservation_already_cancelled` aparece em `role="alert"` e recarrega;
    - sucesso atualiza a linha.
- [X] T044 [US4] [IMPL-FRONT] `frontend/src/app/features/admin/reservations/{agenda.page.ts,cancel-reservation-dialog.component.ts}`, ligando a rota `/admin/reservas` no lugar do componente vazio de T023 (depende de: T023, T043). T043 verde.
- [X] T045 [US4] [TEST-FRONT] `frontend/e2e/us4-agenda.spec.ts` (depende de: T035). Fica verde com T042 e T044. Fluxo:
  - semear reservas em datas e espaços diferentes;
  - a agenda agrupa por data;
  - filtrar por espaço e por período;
  - cancelar com motivo e ver "Cancelada — valor estornado";
  - a data volta à disponibilidade pública;
  - cancelar sem motivo mostra a mensagem.

**Checkpoint US4**: T045 verde.

---

## Phase 7: Polish & cross-cutting

- [X] T046 [P] [TEST-BACK] Ampliar `backend/tests/EasyMenu.IntegrationTests/Isolation/CrossTenantSweepTests.cs` (depende de: T042, T030; FR-024, FR-025, SC-006):
  - todas as operações autenticadas da 002 com ids de A e token de B dão 404;
  - um token da Cozinha em todas as operações de `/api/spaces*` e `/api/reservations*` dá 403;
  - as listagens de B não contêm ids de A.
- [X] T047 [P] [TEST-FRONT] Ampliar `frontend/e2e/mobile-360.spec.ts` com `/m/{slug}/reservar` (com o formulário aberto), `/reserva/{token}`, `/admin/espacos` e `/admin/reservas` (com o diálogo aberto), sem rolagem horizontal e com alvos ≥ 44 px (SC-007) (depende de: T035, T045).
- [X] T048 [IMPL-FRONT] Ajustes responsivos nos SCSS das telas da 002 até T047 ficar verde (depende de: T047).
- [X] T049 [TEST-BACK] **Reativar a checagem completa de pendências**: em `backend/tests/EasyMenu.IntegrationTests/Contract/OpenApiContractTests.cs`, `FeaturesInProgress = []`. A partir daí, qualquer `x-pending` falha (depende de: T017, T019, T026, T028, T030, T042, ou seja, todas as `[IMPL-BACK]` da 002). Se restar algum `x-pending`, a suíte fica vermelha e a task volta para o Dev Back.

### Backlog (sem par por enquanto)

- **BL-03 Anonimização do telefone** após a data da reserva (pendência de LGPD, spec,
  Assumptions; research R17).
- **BL-04 Fotos de espaços removidos** ficam em disco. Limpar junto com a troca de
  `IImageStorage` para S3/R2 (research R6).
- **BL-05 Cobrança antes do save na reserva** (revisão 9): `ReservationService.PlaceAsync` cobra antes do
  `SaveChanges`; quem perde a corrida no índice parcial leva 409 já cobrado. Mesmo padrão do checkout da 001:
  tratar junto com a T139 (idempotência + `RefundAsync`) da 001 quando houver gateway real.
- **BL-06 Foco após cancelar na agenda** (revisão 9, a11y): em `agenda.page.ts` `onCancelled`, o botão some e o
  foco cai no `body` sem anúncio. Focar a linha cancelada ou anunciar "Reserva {código} cancelada" numa live
  region (par TEST-FRONT → IMPL-FRONT).

---

### Ajuste do cliente: calendário e lista de convidados (2026-12-13)

Feito direto pelo Claude Code, com TDD, a pedido do dono (sem o par testador/dev; revisão da Coruja opcional).

- [x] T050 [TEST-BACK] Domínio e endpoints: `Space.GuestListEnabled` (padrão ligado), `Reservation.Guests`, pessoas = 1 + convidados, `partySize` null em espaço sem lista, convidados para espaço sem lista = 400 `validation_failed`
- [x] T051 [IMPL-BACK] Contrato (`guestListEnabled`, `guests`, `partySize` anulável, sem `partySize` no pedido), domínio, serviços e migração `AddReservationGuestList` (espaços existentes com lista ligada; reservas existentes com lista vazia)
- [x] T052 [TEST-FRONT] Reserva: calendário de mês (só dias disponíveis, navegação entre meses), convidados com Enter/"Adicionar", remover, limite da capacidade, espaço sem lista; cadastro do espaço com "Pedir lista de convidados"; lista na agenda e na página da reserva; E2E us2/us3/us4
- [x] T053 [IMPL-FRONT] `DateCalendarComponent` (form control) e lista de convidados na reserva; checkbox no cadastro do espaço; lista na agenda (`<details>`) e na página da reserva

## Dependencies & Execution Order

### Fases

- **Phase 1 (T001–T004)** começa **logo após o commit do contrato**, com prioridade máxima:
  T001→T002 ‖ T003→T004. T005 já está feita.
- **Foundational (T006–T015)**:
  - back: T006→T007, T008→T009→T010→T011;
  - front: T012→T013, T014→T015.
- **US1 (T016–T024)**:
  - back: T016→T017, T018→T019;
  - front: T020→T021, T022→T023;
  - E2E T024 verde com tudo.
- **US2 (T025–T035)**:
  - back depende de US1-back (T017);
  - front: T031/T033 dependem só de T002/T013/T015;
  - E2E T035.
- **US3 (T036–T040)**: só front (+ T030 do back na US2).
- **US4 (T041–T045)**:
  - back depende de T028;
  - front de T023.
- **Polish (T046–T049)**: T049 por último no back.

### Trilhas paralelas por agente

| Momento | Testador Back | Dev Back | Testador Front | Dev Front |
|---|---|---|---|---|
| 0 (imediato) | T003 | T004 | T001 | T002 |
| 1 | T006, T008, T010 | T007, T009, T011 | T012, T014 | T013, T015 |
| 2 | T016, T018 | T017, T019 | T020, T022, T024 | T021, T023 |
| 3 | T025, T027, T029 | T026, T028, T030 | T031, T033, T035, T036, T038 | T032, T034, T037, T039 |
| 4 | T041, T046 | T042 | T040, T043, T045, T047 | T044, T048 |
| 5 | T049 | — | — | — |

## Parallel Examples

```text
# Logo após o commit do contrato (sequência imediata)
Testador Front: T001  →  Dev Front: T002
Testador Back:  T003  →  Dev Back:  T004

# Foundational
Testador Back: T006 ‖ T008 (unidade)  →  T010 (integração, após T009)
Testador Front: T012 ‖ T014

# US2: front não espera o back
Testador Front: T031 ‖ T033 ‖ T036 ‖ T038 (só o client gerado + T013/T015)
```

## Implementation Strategy

1. Phase 1 imediata, para devolver a suíte ao verde. Depois a Foundational.
2. **MVP da feature = US1 + US2**: o Dono cadastra e o consumidor reserva. Revisão da Coruja.
3. US3 (acompanhamento) e US4 (agenda e cancelamento), cada uma com o seu E2E e a sua revisão.
4. Polish e T049, que fecha a 002 com a checagem de pendências estrita de novo.

## Resumo

| Fase | Tarefas | TEST-BACK | IMPL-BACK | TEST-FRONT | IMPL-FRONT |
|---|---|---|---|---|---|
| Setup (códigos) | 5 | 2 | 1 | 1 | 1 |
| Foundational | 10 | 3 | 3 | 2 | 2 |
| US1 | 9 | 2 | 2 | 3 | 2 |
| US2 | 11 | 3 | 3 | 3 | 2 |
| US3 | 5 | 0 | 0 | 3 | 2 |
| US4 | 5 | 1 | 1 | 2 | 1 |
| Polish | 4 | 2 | 0 | 1 | 1 |
| **Total** | **49** | **13** | **10** | **15** | **11** |
