# Quickstart — validação da 002 (Reserva de espaços)

O ambiente é o mesmo da 001: veja o `README.md` da raiz e
`specs/001-mvp-cardapio-pedidos/quickstart.md`. Contrato em
[`/contracts/openapi.yaml`](../../contracts/openapi.yaml), com as operações
`x-feature: 002-reservas-espacos`.

## Suítes (critério de aceite)

```bash
cd backend && dotnet test        # unidade + integração + contrato + isolamento
cd frontend && npm test && npm run build
cd frontend && npm run e2e       # inclui us*-reservation*.spec.ts e admin-tabs-360
```

Ao fim da 002:

- nenhuma operação `x-feature: 002-reservas-espacos` pode continuar com `x-pending`;
- a allowlist `FeaturesInProgress` do `OpenApiContractTests` fica vazia (T049).

## Roteiro manual

| # | Passos | Resultado esperado |
|---|---|---|
| US1 | Como Dono, em `/admin/espacos`, criar "Camarote 1" (12 pessoas, R$ 500,00, sexta e sábado, com foto) e "Mesa VIP" (6 pessoas, R$ 0,00, todos os dias). Desativar a "Mesa VIP". | Os dois aparecem no admin com situação, valor ("Sem custo" para zero) e dias. Sem nenhum dia marcado, ou com capacidade 0, aparece a mensagem da regra. |
| US1 | Logado como Cozinha, abrir `/admin/espacos` e chamar `GET /api/spaces`. | Redirecionado no front; a API dá 403 `forbidden`. |
| US2 | Em aba anônima, abrir `/m/{slug}`. | "Reservar espaço" aparece só porque há espaço ativo. Com todos inativos, a opção some. |
| US2 | Em "Reservar espaço", escolher o Camarote 1. | Só aparecem sextas e sábados de hoje até hoje + 60, pela data de Brasília. |
| US2 | Informar 4 pessoas, nome e `(11) 98765-4321` e confirmar. | Vai para `/reserva/{token}` com código de 6 caracteres, "Confirmada", R$ 500,00 e telefone `•••• 4321`. |
| US2 | Repetir a mesma data noutra aba anônima. | A data não aparece mais. Forçando via API, a resposta é 409 `space_already_reserved`. |
| US3 | Fechar o navegador e reabrir `/m/{slug}`. | "No seu aparelho" lista a reserva (espaço, data e status) com link para a página. |
| US4 | Como Dono, abrir `/admin/reservas`. | Reservas a partir de hoje, agrupadas por data, com telefone completo. Os filtros de período, espaço e status funcionam. |
| US4 | Cancelar com o motivo "Evento fechado". | A agenda e a página da reserva mostram "Cancelada — valor estornado", R$ 500,00 e o motivo. A data volta a ficar disponível. |
| Virada do dia | Às 23h50 de Brasília, reservar para hoje. | Aceito; após a meia-noite, a data anterior é recusada (`invalid_reservation_date`). |
| Isolamento | Com o token do Dono B, chamar `PUT /api/reservations/{idDeA}/cancel`. | 404. |
