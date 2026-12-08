# Contratos da feature 002

Fonte única na raiz (constituição II). Esta pasta não guarda cópias.

- REST: [`/contracts/openapi.yaml`](../../../contracts/openapi.yaml), com 13 operações marcadas
  `x-feature: 002-reservas-espacos` e `x-pending: true` até serem implementadas.
- Tempo real: **nenhum** nesta feature. A página da reserva mostra o status ao abrir ou atualizar
  (FR-019).

## Operações por user story

| Story | Operações |
|---|---|
| US1 Dono cadastra espaços | `GET/POST /api/spaces`, `GET/PUT/DELETE /api/spaces/{id}`, `PUT/DELETE /api/spaces/{id}/photo` |
| US2 Consumidor reserva | `GET /api/public/establishments/{slug}/spaces`, `GET /api/public/establishments/{slug}/spaces/{spaceId}/availability`, `POST /api/public/establishments/{slug}/reservations` |
| US3 Consumidor acompanha | `GET /api/public/reservations/{publicToken}` |
| US4 Agenda e cancelamento | `GET /api/reservations`, `PUT /api/reservations/{reservationId}/cancel` |

## Regras de verificação

- `OpenApiContractTests.Exposed_api_conforms_to_the_contract` compara rotas, status e schemas.
  Operação implementada ainda com `x-pending` falha, e o Dev Back remove o `x-pending` no commit
  que a implementa. O `x-feature` permanece.
- `OpenApiContractTests.Contract_has_no_pending_operations_outside_features_in_progress` só
  aceita `x-pending` em operações cujo `x-feature` está na allowlist `FeaturesInProgress`, hoje
  `["002-reservas-espacos"]`. A task final da 002 esvazia a allowlist.
- 13 códigos novos no `ErrorCode` (research R14). Os primeiros pares da `tasks.md` (T001→T004)
  restauram o build do front e o teste de contrato logo depois do commit do contrato.
