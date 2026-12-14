# Feature Specification: Reserva de Espaços

**Feature Branch**: `002-reservas-espacos`

**Created**: 2026-12-08

**Status**: Draft

**Input**: User description: "Reserva de espaços (lounge, camarote, área VIP, mesa reservada) em bares, boates e restaurantes do EasyMenu. Dono (Owner) cadastra os espaços reserváveis do seu estabelecimento: nome, descrição, foto, capacidade (nº máximo de pessoas), valor da reserva em centavos BRL (pode ser zero) e se está ativo; define em quais dias da semana o espaço aceita reserva; vê a agenda/lista de reservas por data, com filtro, e pode cancelar uma reserva informando o motivo. Consumidor (convidado, sem conta), a partir do cardápio público (/m/{slug}), acessa 'Reservar espaço', vê os espaços ativos com foto, capacidade e valor, escolhe a data, informa o nº de pessoas (até a capacidade), o nome e o telefone (obrigatórios) e confirma; o pagamento é simulado como no checkout (confirmar conta como pago); recebe um código de reserva e uma página da reserva (link com token público não adivinhável) com status; a reserva aparece no histórico do aparelho. Regras: multi-tenant estrito; dinheiro em centavos; não pode haver duas reservas ativas do mesmo espaço na mesma data (concorrência: só a primeira vence); só datas futuras até um limite de antecedência; espaço inativo ou dia não permitido não aceita reserva; a reserva guarda snapshot do nome e do valor do espaço; a cozinha NÃO participa."

## Visão geral

Estende o EasyMenu (feature `001-mvp-cardapio-pedidos`) para que o estabelecimento ofereça
espaços reserváveis (lounge, camarote, área VIP, mesa reservada) e o consumidor reserve um
espaço para uma data, pelo próprio cardápio público, sem criar conta. A reserva é sempre do
espaço inteiro para o dia inteiro. O pagamento continua simulado.

**Perfis**:

- **Dono (Owner)**: cadastra os espaços e administra as reservas do seu estabelecimento.
- **Consumidor (convidado)**: reserva um espaço e acompanha a reserva, sem conta.
- **Equipe da Cozinha (Kitchen)**: não participa desta feature e não tem acesso a espaços nem
  a reservas.

## Clarifications

### Session 2026-12-08

> Perguntas geradas pelo `/speckit-clarify` e respondidas pelo agente de Produto com a opção
> recomendada para o MVP, conforme autorização do dono do projeto.

- Q: A reserva vale para a data inteira ou para um horário/turno específico? → A: Para a data
  inteira (a noite/o dia de funcionamento), sem horário: no máximo uma reserva confirmada por
  espaço e data. Reserva por horário ou turno fica fora do MVP, porque exigiria regras de
  duração e de intervalo entre reservas que o cliente não pediu.
- Q: Quais datas o consumidor pode escolher? → A: De hoje até 60 dias à frente, inclusive,
  pela data de Brasília. Hoje é aceito enquanto o dia não terminar, porque reservar camarote
  ou mesa para a mesma noite é o caso mais comum em bares e boates; datas passadas e além de
  60 dias são recusadas.
- Q: O consumidor pode cancelar a própria reserva pelo app? → A: Não no MVP; só o Dono cancela.
  A página da reserva orienta o consumidor a falar com o estabelecimento para desistir ou
  mudar a data. Isso evita regras de prazo e multa de cancelamento agora.
- Q: O que acontece com o valor pago quando o Dono cancela uma reserva? → A: Como o pagamento
  é simulado, o cancelamento registra o valor como estornado integralmente (estorno simulado,
  sem movimentar dinheiro). A agenda e a página da reserva mostram "Cancelada — valor
  estornado" com o valor; reservas de valor zero mostram apenas "Cancelada".
- Q: Como o telefone do consumidor é tratado, já que é dado pessoal (LGPD)? → A: É coletado só
  para o estabelecimento contatar o cliente sobre a reserva, finalidade informada no
  formulário. Aceita apenas números brasileiros com DDD (10 ou 11 dígitos, ignorando
  pontuação e espaços). O telefone completo é visível só ao Dono daquele estabelecimento; a
  página da reserva mostra o telefone mascarado (apenas os 4 últimos dígitos). Nunca aparece em
  páginas públicas nem para a Cozinha. Exclusão ou anonimização automática após a data fica
  fora do MVP (registrada como pendência).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Dono cadastra os espaços reserváveis (Priority: P1)

O dono de uma boate cadastra os espaços que podem ser reservados, por exemplo "Camarote 1"
(até 12 pessoas, R$ 500,00) e "Mesa VIP" (até 6 pessoas, sem custo). Para cada espaço informa
nome, descrição, foto, capacidade máxima, valor da reserva e se está ativo, e marca em quais
dias da semana ele aceita reserva (ex.: só sexta e sábado). Pode editar, desativar e remover
espaços.

**Why this priority**: sem espaços cadastrados não existe o que reservar; é a base da feature
e permite ao dono organizar sua oferta antes de abrir as reservas ao público.

**Independent Test**: logado como Dono, cadastrar 2 espaços (um com valor zero), definir os
dias da semana de cada um, desativar um deles e verificar que tudo foi salvo e aparece na área
administrativa com a situação correta.

**Acceptance Scenarios**:

1. **Given** um Dono autenticado, **When** ele cadastra o espaço "Camarote 1" com descrição,
   foto, capacidade 12, valor R$ 500,00, ativo e dias sexta e sábado, **Then** o espaço é salvo
   com esses dados e aparece na lista de espaços do estabelecimento.
2. **Given** o formulário de espaço, **When** o Dono informa valor R$ 0,00, **Then** o espaço é
   salvo como reserva sem custo.
3. **Given** o formulário de espaço, **When** o Dono deixa o nome vazio, informa capacidade
   menor que 1, valor negativo ou nenhum dia da semana, **Then** o espaço não é salvo e a
   mensagem explica a regra violada.
4. **Given** um espaço ativo, **When** o Dono o desativa, **Then** ele deixa de aceitar novas
   reservas e some da lista pública, mas continua na área administrativa.
5. **Given** um espaço com reservas confirmadas para datas futuras, **When** o Dono altera o
   valor, a capacidade, os dias da semana ou o desativa, **Then** as reservas já confirmadas
   continuam válidas e inalteradas.
6. **Given** um usuário da Cozinha autenticado, **When** ele tenta acessar a gestão de espaços
   ou de reservas, **Then** o acesso é negado.
7. **Given** dois estabelecimentos, **When** o Dono de A lista ou tenta editar um espaço de B
   diretamente, **Then** não vê nem altera nada de B.

---

### User Story 2 - Consumidor reserva um espaço (pagamento simulado) (Priority: P2)

Um cliente abre o cardápio público do estabelecimento e toca em "Reservar espaço". Vê os
espaços ativos com foto, descrição, capacidade e valor, escolhe um espaço e uma data
disponível, informa o número de pessoas, seu nome e telefone e confirma. O pagamento é
simulado: confirmar conta como pago. O cliente recebe na hora um código de reserva e é levado
à página da reserva.

**Why this priority**: é a jornada que gera receita e o motivo do pedido do cliente; depende
apenas dos espaços cadastrados (P1).

**Independent Test**: com um espaço ativo cadastrado, abrir o link público sem login, entrar
em "Reservar espaço", escolher uma data permitida, informar 4 pessoas, nome e telefone,
confirmar e verificar que a reserva foi criada como paga, com o valor do espaço e um código de
reserva; tentar reservar o mesmo espaço na mesma data e verificar que é recusado.

**Acceptance Scenarios**:

1. **Given** um estabelecimento com espaços ativos, **When** o consumidor abre o cardápio
   público, **Then** vê a opção "Reservar espaço"; **When** a aciona, **Then** vê apenas os
   espaços ativos, com nome, descrição, foto, capacidade e valor (ou "Sem custo" quando zero).
2. **Given** um estabelecimento sem espaços ativos, **When** o consumidor abre o cardápio
   público, **Then** a opção "Reservar espaço" não é exibida.
3. **Given** um espaço escolhido, **When** o consumidor seleciona a data, **Then** só consegue
   escolher datas permitidas: de hoje até 60 dias à frente, em dia da semana habilitado para o
   espaço e sem reserva confirmada para aquele espaço.
4. **Given** espaço, data, número de pessoas entre 1 e a capacidade, nome e telefone válidos,
   **When** o consumidor confirma, **Then** a reserva é registrada como paga pelo valor vigente
   do espaço, recebe um código de reserva e o consumidor é levado à página da reserva.
5. **Given** o formulário de reserva, **When** o consumidor deixa nome ou telefone vazios,
   informa telefone inválido ou número de pessoas acima da capacidade, **Then** a reserva não
   é criada e a mensagem indica o campo a corrigir.
6. **Given** dois consumidores tentando reservar o mesmo espaço na mesma data quase ao mesmo
   tempo, **When** ambos confirmam, **Then** apenas a primeira confirmação é aceita e a
   segunda recebe a mensagem de que o espaço já está reservado naquela data, podendo escolher
   outra data ou espaço.
7. **Given** um espaço que foi desativado, ou teve o dia da semana desabilitado, depois que o
   consumidor abriu o formulário, **When** ele confirma, **Then** a reserva é recusada com
   mensagem clara.
8. **Given** um slug inexistente, **When** alguém acessa a reserva de espaços desse endereço,
   **Then** vê a página de "estabelecimento não encontrado".

---

### User Story 3 - Consumidor acompanha a reserva (Priority: P3)

Depois de confirmar, o consumidor fica (ou volta) à página da reserva, que mostra o código de
reserva, o espaço, a data, o número de pessoas, o valor pago e o status. A reserva também
aparece no histórico do aparelho, junto dos pedidos, para ele reabrir depois. Se o
estabelecimento cancelar, a página mostra o cancelamento e o motivo.

**Why this priority**: dá segurança ao consumidor para chegar ao local com a reserva em mãos,
mas a reserva já existe e é válida sem essa página.

**Independent Test**: criar uma reserva, fechar e reabrir o navegador no mesmo aparelho,
abri-la pelo histórico e conferir os dados; cancelar a reserva como Dono e verificar que a
página passa a mostrar "Cancelada" com o motivo.

**Acceptance Scenarios**:

1. **Given** uma reserva recém-confirmada, **When** o consumidor está na página da reserva,
   **Then** vê o código de reserva, o nome do estabelecimento, o nome do espaço, a data, o
   número de pessoas, o nome informado, o valor pago e o status "Confirmada".
2. **Given** uma reserva feita no aparelho, **When** o consumidor fecha e reabre o navegador e
   abre o histórico do aparelho, **Then** a reserva aparece identificada como reserva (espaço,
   data e status) e leva à página da reserva.
3. **Given** uma reserva de R$ 500,00 cancelada pelo Dono, **When** o consumidor abre a página
   da reserva, **Then** vê o status "Cancelada — valor estornado", o valor de R$ 500,00 e o
   motivo informado.
4. **Given** alguém sem o link da reserva, **When** tenta abrir a página informando apenas o
   código de reserva ou um identificador inventado, **Then** recebe "reserva não encontrada".
5. **Given** o Dono alterou o nome ou o valor do espaço depois da reserva, **When** o
   consumidor abre a página da reserva, **Then** continua vendo o nome e o valor registrados no
   momento da reserva.
6. **Given** uma reserva confirmada, **When** o consumidor abre a página da reserva, **Then**
   vê o telefone mascarado (apenas os 4 últimos dígitos), não encontra opção de cancelar ou
   alterar e vê a orientação de falar com o estabelecimento para isso.

---

### User Story 4 - Dono vê a agenda de reservas e cancela (Priority: P4)

O Dono consulta as reservas do seu estabelecimento organizadas por data, filtrando por
período, espaço e status, e vê os dados de contato de cada reserva. Quando precisa (ex.:
evento fechado, manutenção), cancela uma reserva informando o motivo, que fica visível para o
consumidor.

**Why this priority**: necessário para operar no dia a dia e conferir quem chega, mas as
reservas já funcionam ponta a ponta sem a agenda.

**Independent Test**: com reservas em datas e espaços diferentes, abrir a agenda como Dono,
filtrar por um espaço e por um período e verificar o resultado; cancelar uma reserva com
motivo e verificar que a data volta a ficar disponível para aquele espaço.

**Acceptance Scenarios**:

1. **Given** reservas no estabelecimento, **When** o Dono abre a agenda, **Then** vê as
   reservas a partir da data de hoje, agrupadas por data em ordem crescente, com código,
   espaço, número de pessoas, nome, telefone, valor e status.
2. **Given** a agenda aberta, **When** o Dono filtra por período, por espaço e/ou por status,
   **Then** vê apenas as reservas que atendem aos filtros, incluindo datas passadas quando o
   período as abranger.
3. **Given** uma reserva confirmada, **When** o Dono a cancela informando um motivo, **Then** a
   reserva passa a "Cancelada" (com "valor estornado" quando o valor for maior que zero), o
   motivo fica registrado e visível na agenda e na página da reserva, e a data volta a ficar
   disponível para nova reserva daquele espaço.
4. **Given** uma reserva confirmada, **When** o Dono tenta cancelá-la sem motivo, **Then** o
   cancelamento é recusado com mensagem pedindo o motivo.
5. **Given** uma reserva já cancelada, **When** o Dono tenta cancelá-la de novo, **Then** a
   ação é recusada informando que a reserva já está cancelada.
6. **Given** dois estabelecimentos, **When** o Dono de A abre a agenda ou tenta cancelar uma
   reserva de B diretamente, **Then** não vê nem altera nada de B.

---

### Edge Cases

- Dois consumidores confirmam o mesmo espaço e data ao mesmo tempo: apenas uma reserva é
  criada; a outra tentativa recebe "espaço já reservado nesta data".
- Data no passado, mais de 60 dias à frente ou em dia da semana não habilitado, enviada mesmo
  burlando a tela: recusada pelo sistema.
- Telefone com menos de 10 ou mais de 11 dígitos, ou com letras: recusado; pontuação e espaços
  (ex.: "(11) 98765-4321") são aceitos e descartados.
- Espaço desativado, removido ou com o dia desabilitado entre a escolha e a confirmação:
  reserva recusada com mensagem clara.
- Valor do espaço alterado entre a abertura do formulário e a confirmação: a reserva é
  registrada pelo valor vigente no momento da confirmação, que é o valor mostrado na página da
  reserva.
- Consumidor manipula o valor enviado na confirmação: valores enviados pelo cliente são
  ignorados; o valor é sempre o do espaço no sistema.
- Número de pessoas zero, negativo ou acima da capacidade: recusado.
- Nome muito longo ou com caracteres especiais: aceito até o limite de tamanho e exibido de
  forma segura.
- Reserva cancelada libera a data: um novo consumidor pode reservar o mesmo espaço naquela data.
- Dono desativa um espaço ou desabilita um dia da semana com reservas futuras confirmadas: as
  reservas continuam válidas; se quiser, o Dono as cancela individualmente informando o motivo.
- Dono tenta remover um espaço que tem reservas confirmadas em datas futuras: remoção
  recusada, com orientação para desativar o espaço ou cancelar as reservas antes.
- Espaço removido: reservas antigas continuam exibindo nome e valor graças ao snapshot.
- Virada do dia: "hoje" e "datas futuras" são calculados pelo horário do estabelecimento, não
  pelo relógio do aparelho do consumidor.

## Requirements *(mandatory)*

### Functional Requirements

**Espaços (Dono)**

- **FR-001**: O Dono MUST poder criar, editar, listar, ativar/desativar e remover espaços
  reserváveis do seu estabelecimento.
- **FR-002**: Cada espaço MUST ter: nome (obrigatório, até 80 caracteres), descrição
  (opcional, até 500 caracteres), foto (opcional, enviada como arquivo de imagem, com imagem
  padrão quando ausente), capacidade (inteiro de 1 a 500 pessoas), valor da reserva (inteiro
  em centavos BRL, maior ou igual a zero), situação (ativo/inativo) e dias da semana em que
  aceita reserva (ao menos um).
- **FR-003**: Valores monetários MUST ser inteiros em centavos de real (BRL) e exibidos no
  formato brasileiro; valor zero MUST ser exibido como "Sem custo".
- **FR-004**: Alterações em um espaço (valor, capacidade, dias, situação, nome) MUST NOT
  alterar reservas já confirmadas.
- **FR-005**: Um espaço com reservas confirmadas em datas de hoje em diante MUST NOT poder ser
  removido; espaços sem essas reservas podem ser removidos.

**Reserva pelo consumidor**

- **FR-006**: O cardápio público (`/m/{slug}`) MUST oferecer a opção "Reservar espaço" quando
  o estabelecimento tiver ao menos um espaço ativo, e MUST ocultá-la caso contrário.
- **FR-007**: A lista pública de espaços MUST exibir apenas espaços ativos do estabelecimento,
  com nome, descrição, foto, capacidade e valor.
- **FR-008**: A reserva MUST ser do espaço inteiro para a data inteira (sem horário), com no
  máximo uma reserva confirmada por espaço e data.
- **FR-009**: O sistema MUST aceitar reserva apenas para datas de hoje até 60 dias à frente
  (inclusive), pela data de Brasília, em dia da semana habilitado para o espaço e com o espaço
  ativo; o sistema MUST indicar ao consumidor quais datas estão disponíveis para o espaço
  escolhido.
- **FR-010**: O consumidor MUST informar nome (obrigatório, até 60 caracteres) e telefone
  (obrigatório). Quando o espaço pede lista de convidados (padrão), MUST informar o nome de cada
  convidado (até 60 caracteres), um por vez, e o número de pessoas é quem reserva + convidados,
  até a capacidade do espaço. Sem lista, a reserva não registra pessoas. *(Ajuste do cliente,
  2026-12-13: substituiu o campo numérico "Pessoas".)*
- **FR-010c**: O Dono MUST poder ligar ou desligar, por espaço, o pedido da lista de convidados
  (ligado por padrão). A lista MUST aparecer para o Dono na agenda e para o consumidor na página
  da reserva.
- **FR-009a**: A data MUST ser escolhida num calendário de mês em que só os dias disponíveis podem
  ser escolhidos. *(Ajuste do cliente, 2026-12-13: substituiu a lista de datas.)*
- **FR-010a**: O telefone MUST ser um número brasileiro com DDD, com 10 ou 11 dígitos depois de
  descartar pontuação e espaços; o formulário MUST informar que o telefone serve apenas para o
  estabelecimento contatar o cliente sobre a reserva.
- **FR-010b**: O telefone completo MUST ser visível apenas ao Dono do estabelecimento da
  reserva; a página da reserva MUST exibi-lo mascarado (somente os 4 últimos dígitos) e ele
  MUST NOT aparecer em nenhuma outra página pública nem para a Cozinha.
- **FR-011**: O pagamento MUST ser simulado: toda confirmação válida MUST resultar em reserva
  paga, inclusive quando o valor for zero, sem validar dados de pagamento.
- **FR-012**: O valor da reserva MUST ser definido pelo sistema a partir do valor vigente do
  espaço no momento da confirmação; valores enviados pelo consumidor MUST ser ignorados.
- **FR-013**: A reserva MUST guardar snapshot do nome e do valor do espaço no momento da
  confirmação; alterações ou remoção posteriores do espaço MUST NOT alterar reservas
  existentes.
- **FR-014**: Quando duas confirmações concorrerem pelo mesmo espaço e data, apenas a primeira
  MUST ser aceita; a outra MUST ser recusada com mensagem de que o espaço já está reservado
  naquela data.
- **FR-015**: Cada reserva confirmada MUST receber um código de reserva de 6 caracteres
  aleatórios (letras maiúsculas e dígitos, excluindo os ambíguos 0, O, 1, I e L), único entre
  as reservas do estabelecimento. O código tem 6 caracteres para não ser confundido com o
  código de retirada de pedidos, que tem 4.

**Acompanhamento**

- **FR-016**: Após confirmar, o consumidor MUST ser levado à página da reserva, que exibe
  código de reserva, estabelecimento, espaço, data, número de pessoas, nome informado, valor
  pago e status (e o motivo, quando cancelada).
- **FR-017**: A página da reserva MUST ser acessível apenas pelo link da reserva, que contém um
  identificador longo e não adivinhável; o código de reserva sozinho MUST NOT dar acesso à
  página nem aos dados da reserva.
- **FR-018**: A reserva MUST aparecer no histórico do aparelho em que foi feita, junto dos
  pedidos e identificada como reserva, permitindo reabrir a página depois de fechar o
  navegador.
- **FR-019**: A página da reserva MUST exibir o status atual sempre que for aberta ou
  atualizada.
- **FR-019a**: O consumidor MUST NOT poder cancelar nem alterar a reserva pelo app; a página da
  reserva MUST orientá-lo a falar com o estabelecimento para desistir ou mudar a data.

**Agenda e cancelamento (Dono)**

- **FR-020**: O Dono MUST poder consultar as reservas do seu estabelecimento agrupadas por
  data, por padrão a partir de hoje em ordem crescente, com filtros por período, espaço e
  status, vendo código, espaço, data, número de pessoas, nome, telefone, valor e status.
- **FR-021**: O Dono MUST poder cancelar uma reserva confirmada informando um motivo
  obrigatório (até 200 caracteres); reservas canceladas MUST NOT poder ser canceladas de novo.
- **FR-022**: O cancelamento MUST liberar a data daquele espaço para novas reservas.
- **FR-023**: O motivo do cancelamento MUST ficar registrado e visível ao Dono e ao consumidor.
- **FR-023a**: Ao cancelar uma reserva com valor maior que zero, o sistema MUST registrar o
  estorno simulado do valor integral, sem movimentar dinheiro; a agenda e a página da reserva
  MUST exibir "Cancelada — valor estornado" com o valor. Reservas de valor zero exibem apenas
  "Cancelada".

**Isolamento e acesso**

- **FR-024**: Espaços e reservas MUST pertencer a exatamente um estabelecimento; nenhum usuário
  autenticado MUST conseguir ler ou alterar espaços ou reservas de outro estabelecimento, e
  tentativas de acesso cruzado MUST resultar em "não encontrado" ou "acesso negado".
- **FR-025**: Usuários da Cozinha MUST NOT ter acesso a espaços nem a reservas.
- **FR-026**: As páginas públicas (lista de espaços e página da reserva) MUST expor apenas os
  dados necessários ao consumidor, nunca dados de outras reservas ou de outros
  estabelecimentos.

### Key Entities

- **Espaço**: área reservável de um estabelecimento (lounge, camarote, área VIP, mesa
  reservada). Atributos: nome, descrição, foto, capacidade, valor da reserva em centavos,
  situação (ativo/inativo), dias da semana habilitados. Pertence a um estabelecimento.
- **Reserva**: compra paga de um espaço para uma data por um consumidor convidado. Atributos:
  identificador público não adivinhável (usado no link), código de reserva, data reservada,
  número de pessoas, nome e telefone do consumidor, snapshot do nome e do valor do espaço,
  status (Confirmada, Cancelada), motivo do cancelamento, indicação de estorno simulado,
  data/hora da criação e do cancelamento. Pertence a um estabelecimento e referencia (sem depender de) o espaço.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um Dono consegue cadastrar um espaço com foto e dias da semana em menos de 3
  minutos.
- **SC-002**: Um consumidor consegue, a partir do cardápio público, reservar um espaço em menos
  de 2 minutos.
- **SC-003**: 0 casos de duas reservas confirmadas para o mesmo espaço na mesma data, inclusive
  sob confirmações simultâneas.
- **SC-004**: 0 reservas aceitas para data passada, mais de 60 dias à frente, em dia não
  habilitado, para espaço inativo ou acima da capacidade.
- **SC-005**: 100% das reservas mantêm nome e valor originais após qualquer alteração ou
  remoção posterior do espaço.
- **SC-006**: 0 casos de espaços ou reservas de um estabelecimento visíveis ou alteráveis por
  usuários de outro estabelecimento ou pela Cozinha nos testes de isolamento.
- **SC-007**: As telas de reserva do consumidor e a agenda do Dono são plenamente utilizáveis
  em celulares a partir de 360 px de largura, sem rolagem horizontal.

## Assumptions

- Esta feature depende do MVP (`001-mvp-cardapio-pedidos`): conta do Dono, estabelecimento,
  cardápio público por slug, histórico do aparelho e pagamento simulado já existem.
- Pagamento real, sinal parcial, reserva por horário ou por turno, reserva de vários espaços
  numa mesma confirmação, lista de convidados, consumação mínima, bloqueio manual de datas
  específicas (feriados/eventos), lista de espera, notificações por SMS/WhatsApp/e-mail e
  check-in na entrada estão fora do escopo.
- A Cozinha não participa: reservas não aparecem no painel da Cozinha.
- A foto do espaço é um arquivo de imagem enviado pelo Dono, com as mesmas regras de formato e
  tamanho das fotos de itens do cardápio.
- Todos os estabelecimentos operam no horário de Brasília no MVP; "hoje" e as datas da reserva
  usam esse fuso.
- Cancelamento ou alteração pelo consumidor, prazo e multa de cancelamento, e exclusão ou
  anonimização automática do telefone após a data da reserva ficam fora do MVP. A anonimização
  fica registrada como pendência de LGPD para uma próxima feature.
