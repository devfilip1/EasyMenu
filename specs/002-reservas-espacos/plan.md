# Implementation Plan: Reserva de Espaços

**Branch**: `002-reservas-espacos` | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-reservas-espacos/spec.md`

## Summary

O Dono cadastra espaços reserváveis: nome, descrição, foto, capacidade, valor (que pode ser zero),
situação e dias da semana. O consumidor convidado reserva o espaço inteiro para uma data inteira
a partir do cardápio público, com pagamento simulado, e recebe um código de 6 caracteres e uma
página com token público. O Dono vê a agenda e cancela com motivo (estorno simulado). A Cozinha
não participa.

Abordagem: reaproveitar toda a arquitetura da 001:

- tenant filter, FK composta de tenant e ProblemDetails com `code`;
- `IImageStorage`, `IPaymentGateway`, rate limit e padrão de a11y;
- `OrderHistoryStore`, `publicToken` e teste de contrato.

O que é novo:

- datas `DateOnly` no fuso de Brasília via `IBusinessCalendar`;
- índice único parcial para a concorrência;
- *soft delete* de espaços para manter a FK das reservas.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 6 / Angular 22 (igual à 001)

**Primary Dependencies**: as mesmas da 001, sem pacote novo. `TimeZoneInfo` com ID IANA
`America/Sao_Paulo` vem do próprio .NET.

**Storage**:

- PostgreSQL 17, com as tabelas `spaces` e `reservations` (migration `AddSpacesAndReservations`);
- fotos em `Storage:ImagesPath`.

**Testing**:

- Back: xUnit, FluentAssertions, Testcontainers e `FakeTimeProvider`, este último para a virada
  do dia em São Paulo.
- Front: Vitest.
- E2E: Playwright.

**Target Platform**: igual à 001; páginas públicas mobile-first a partir de 360 px (SC-007).

**Project Type**: aplicação web (`backend/` + `frontend/`).

**Performance Goals**: a disponibilidade calcula no máximo 61 datas com uma consulta; a agenda é
paginada (50 por página, máximo 200).

**Constraints**:

- isolamento multi-tenant;
- dinheiro em centavos;
- datas no fuso do estabelecimento (Brasília no MVP);
- uma reserva confirmada por espaço e data, garantida no banco;
- 1 réplica da API (checklist de deploy da 001).

**Scale/Scope**:

- 13 operações REST novas;
- 4 telas novas: `/m/:slug/reservar`, `/reserva/:publicToken`, `/admin/espacos` e
  `/admin/reservas`;
- o bloco "No seu aparelho" no cardápio público.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Como o plano atende | Status |
|---|---|---|
| I. TDD | Toda `[IMPL-*]` depende de `[TEST-*]` anterior. A única exceção de ordem é a de T003/T004, cujo teste "vermelho" já existe: é o `OpenApiContractTests`, que o commit do contrato deixa vermelho. Mesmo assim T003 amplia o `ErrorHandlingTests` antes de T004. IMPL nunca edita teste. | ✅ |
| II. Contrato Primeiro | 13 operações com `x-pending` + `x-feature` commitadas **antes** das tasks. O teste de pendências foi ajustado pelo Testador **antes** do contrato (`b3c3e52`, regra `FeaturesInProgress`). Os schemas seguem a convenção `[T, "null"]` para opcionais. | ✅ |
| III. Isolamento Multi-tenant | `Space` e `Reservation` são [T], com query filter e interceptor. FK composta `reservations(establishment_id, space_id)` → `spaces(establishment_id, id)`. 404 em acesso cruzado, Cozinha 403 (FR-025). Teste de isolamento por endpoint e varredura `CrossTenantSweepTests` estendida (T046). | ✅ |
| IV. Integridade Monetária e Snapshots | `PriceCents` `long` (≥ 0). A reserva guarda snapshot de nome e valor. O valor é sempre do servidor (FR-012). O estorno é simulado e registrado em centavos. | ✅ |
| V. Simplicidade | Sem tempo real e sem fuso por estabelecimento. Valor zero não chama o gateway. Reusa `OrderHistoryStore`, `IImageStorage` e `IPaymentGateway`. Nada de reserva por horário, lista de espera ou notificações. | ✅ |

**Re-check pós-design**: ✅ sem violações. O *soft delete* de `Space` é a menor mudança que
preserva a FK de tenant e a remoção pedida em FR-005 (research R5).

## Project Structure

### Documentation (this feature)

```text
specs/002-reservas-espacos/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R17
├── data-model.md        # Space, Reservation, índices
├── quickstart.md
├── contracts/README.md  # aponta para /contracts/openapi.yaml (x-feature 002)
├── checklists/
└── tasks.md
```

### Source Code (repository root)

```text
backend/
├── src/
│   ├── EasyMenu.Domain/Reservations/      # Space, Weekday(s), Reservation, ReservationStatus,
│   │                                      # ReservationCode, BrazilianPhone
│   ├── EasyMenu.Application/
│   │   ├── Abstractions/                  # IBusinessCalendar, IReservationCodeGenerator (+ PaymentRequest.ReferenceId)
│   │   ├── Common/                        # BusinessCalendar, ReservationOptions, ErrorCodes (+13), UniqueConstraints (+1)
│   │   └── Reservations/                  # SpaceService, PublicSpaceService, ReservationService,
│   │                                      # ReservationAdminService, RandomReservationCodeGenerator, mappings
│   ├── EasyMenu.Infrastructure/Persistence/
│   │   ├── Configurations/                # SpaceConfiguration, ReservationConfiguration
│   │   └── Migrations/                    # AddSpacesAndReservations
│   └── EasyMenu.Api/
│       ├── Controllers/                   # SpacesController, ReservationsController,
│       │                                  # PublicSpacesController, PublicReservationsController
│       └── RateLimiting/                  # + política "reservation"
└── tests/
    ├── EasyMenu.UnitTests/Domain/Reservations/ + Application/BusinessCalendarTests.cs
    └── EasyMenu.IntegrationTests/
        ├── Infrastructure/ApiDriver.Reservations.cs
        ├── Spaces/  Reservations/  PublicReservations/  Persistence/
        └── Contract/                      # FeaturesInProgress (ajustado em b3c3e52)

frontend/src/app/
├── core/storage/order-history.store.ts    # + kind 'reservation' (research R11)
├── shared/reservations/                   # rótulos de dias/datas pt-BR, máscara do telefone
└── features/
    ├── reservations/                      # reserve.page (/m/:slug/reservar), reservation.page (/reserva/:publicToken)
    ├── public-menu/                       # + link "Reservar espaço" e bloco "No seu aparelho"
    └── admin/
        ├── spaces/                        # spaces.page + space-form (/admin/espacos)
        └── reservations/                  # agenda.page + cancel dialog (/admin/reservas)
frontend/e2e/                              # us1-spaces, us2-reservation, us3-reservation-page, us4-agenda, mobile-360 (+rotas), admin-tabs-360 (8 abas)
```

**Structure Decision**: as mesmas pastas da 001. Uma pasta de feature `Reservations` em cada
camada do back e `features/reservations` + `features/admin/{spaces,reservations}` no front.

Rotas novas do front:

| Rota | Acesso |
|---|---|
| `/m/:slug/reservar` | público |
| `/reserva/:publicToken` | público |
| `/admin/espacos` e `/admin/reservas` | `ownerGuard` |

## Decisões-chave (detalhes em research.md)

1. **Datas** (R1): `DateOnly`/`date`. "Hoje" é calculado no servidor por `IBusinessCalendar`
   (`America/Sao_Paulo`, janela de 60 dias, configuráveis em `Reservations:*`). O endpoint
   público devolve `today` e `maxDate`.
2. **Concorrência** (R3): índice único parcial `(space_id, reservation_date) WHERE status =
   'confirmed'`. A violação 23505 vira 409 `space_already_reserved` (padrão R17 da 001), e o
   cancelamento libera a data.
3. **Código e token** (R4): 6 caracteres do alfabeto do código de retirada, únicos por
   estabelecimento; token de 43 caracteres; retry em colisão.
4. **Remoção de espaço** (R5): *soft delete* + FK composta de tenant da reserva para o espaço;
   409 se houver reserva confirmada de hoje em diante.
5. **Pagamento** (R7): `IPaymentGateway`, com `PaymentRequest.OrderId` renomeado para
   `ReferenceId`. Valor zero não chama o gateway. O cancelamento registra o estorno simulado sem
   chamar o gateway.
6. **Telefone** (R8): o domínio normaliza para dígitos (10 ou 11). Só o Dono vê o número
   completo; o consumidor vê `customerPhoneLast4`.
7. **Rate limit** (R9): política `reservation` no POST público.
8. **Histórico** (R11): `OrderHistoryStore` com `kind`, compatível com as entradas antigas,
   mais o bloco "No seu aparelho" com o status atual das reservas.
9. **Navegação** (R12): 8 abas no admin, que precisam continuar cabendo em 360 px. "Reservar
   espaço" depende de `GET …/spaces`, sem mudar o `PublicMenu` da 001.
10. **Contrato** (R13/R14): `x-feature` + allowlist no teste; 13 códigos novos, restaurados pelos
    pares T001→T002 e T003→T004 em sequência imediata.

## Ordem de execução e paralelismo

1. **Phase 1 (imediata, logo após o commit do contrato)**: T001→T002 (front) ‖ T003→T004
   (back). Restaura o build e o teste de contrato.
2. **Foundational**: calendário, domínio, persistência e migration no back ‖ histórico do
   aparelho e utilitários de data no front.
3. **US1 → US2 → US3/US4**:
   - o back de cada story depende do back anterior (dados);
   - o front de cada story só precisa do client gerado, então anda em paralelo com o back.
4. **Polish**: varredura de isolamento, 360 px e esvaziamento da allowlist (T049, por último).

## Riscos

| Risco | Mitigação |
|---|---|
| Virada do dia errada (UTC × Brasília) | `IBusinessCalendar` com `FakeTimeProvider` nos testes, nos limites 02:59Z e 03:00Z (T006, T027). |
| 8 abas no admin estourando 360 px | E2E `admin-tabs-360` atualizado (T022). O wrap já existe desde a 001 (T158). |
| `PaymentRequest` renomeado afeta o checkout | Só renomeia, e a suíte da 001 continua verde (T011). |
| Telefone pessoal (LGPD) | Exposição mínima (R8). A anonimização após a data fica no backlog BL-03. |
| Fotos de espaços removidos ficam em disco | Backlog BL-04, junto com S3/R2. |

## Complexity Tracking

Nenhuma violação da constituição a justificar.
