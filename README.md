<!-- Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde -->
# Take3

![Plataforma](https://img.shields.io/badge/plataforma-Windows-blue)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x-512bd4)
![Licen%C3%A7a](https://img.shields.io/badge/licen%C3%A7a-MIT-green)

<p align="center">
  <a href="https://www.takeodev.com/">
    <img src="https://www.takeodev.com/files/logo_takeo.png" alt="Desenvolvedor Takeo" width="120">
  </a>
</p>

---

**Take3** é um comparativo de código-fonte de **3 pontas** (BASE, ORIGEM e DESTINO). Mostra, arquivo por arquivo, o que
copiar, o que se junta sozinho e onde há conflito, para levar alterações de uma versão para outra com segurança.
Roda em qualquer micro Windows, sem instalar nem configurar nada.

> 🔒 O inventário só **lê** os fontes: eles só mudam quando você manda gravar, sempre com backup. Nada é enviado para fora do
> seu computador.

---

## <span id="sumario"></span> 📘 Sumário

- [Sobre](#1-sobre)
- [Recursos](#2-recursos)
- [Como Utilizar](#3-uso)
- [Estrutura da Pasta](#4-estrutura)
- [Outras Linguagens](#5-linguagens)
- [Compilar](#6-compilar)
- [Notas Importantes](#7-notas)
- [Desenvolvedor](#8-desenvolvedor)
- [Licença](#9-licenca)
- [Contribuições](#10-contribuicoes)

---

## <span id="1-sobre"></span> 1. Sobre

Em uma migração ou em um merge entre equipes, três versões do mesmo fonte se encontram:

- **BASE**: a versão de onde os dois lados partiram.
- **ORIGEM**: a versão que traz as alterações.
- **DESTINO**: a versão que vai receber as alterações.

O Take3 compara as três, classifica cada arquivo (sem mudança, só na origem, merge automático, conflito, novo, removido...)
e gera um relatório visual completo, com histórico por projeto para acompanhar a evolução do trabalho.

[Voltar ao Sumário](#sumario)

---

## <span id="2-recursos"></span> 2. Recursos

- Um único arquivo, portátil: copie o `Take3.exe` e dê dois cliques. As pastas que faltarem são criadas na hora.
- Painel no navegador com servidor interno só local (`127.0.0.1`), sem janela de prompt e com botão **Encerrar o Take3**.
- Identificação automática do projeto, da linguagem e da geração de cada pasta.
- Projetos separados, cada um com histórico, relatórios e configuração próprios (renomear, arquivar e excluir).
- Relatório montado na hora com o modelo atual (melhorias visuais valem para os inventários antigos), exportável em HTML único.
- Histórico leve: guarda só o CSV e as opções de cada execução, sem copiar os fontes.
- Excluir do histórico as execuções que não interessam mais.
- Refazer inventários antigos com a análise atual, enquanto as pastas das versões existirem.
- Evolução real entre execuções: o que foi resolvido, o que diminuiu e o que continua pendente.
- Comparador lado a lado (origem x destino, com a base nos bastidores): copiar trechos nos dois sentidos, editar e gravar com backup.
- Conversão por regras (`conversao.json` do perfil e do projeto) ao levar um trecho da origem para o destino, com prévia.
- Merge assistido, por arquivo ou no projeto todo: aplica o que não conflita, já convertido, e deixa para você só as decisões.
- Regras de conversão criadas a partir de um conflito, com teste na hora, e uma tela para ligar, desligar, editar e excluir as do projeto.
- Sugestão de regras a partir das trocas que se repetem entre a base e o destino, com o efeito nos conflitos antes de criar.
- Na página Arquivos, marcar como resolvido ou ignorar um arquivo ou uma pasta direto pelo menu (⋯ ou botão direito).
- No merge assistido, copiar a origem, a base ou o destino e colar no resultado para ajustar.
- Conferência das adaptações: o que o destino mudou da base onde a origem não mexeu, com alerta para valor trocado, atribuição repetida, conversão fora do padrão e código comentado.
- Telas em formatos diferentes: o que mudou por componente, com propriedade, antes e depois, e os itens novos e removidos.
- Arquivos resolvidos, conferência final do destino e conclusão do merge (a origem vira a base do próximo).
- Nova versão do destino em uma pasta datada, sem tocar na versão atual.
- Associação de arquivos renomeados entre as versões.
- Comparação e junção em 3 vias próprias (diff mínimo, equivalente a `git diff --minimal`).
- Tema claro e escuro, Tour guiado no painel e no relatório.
- Perfis de linguagem em arquivos JSON, sem recompilar.

[Voltar ao Sumário](#sumario)

---

## <span id="3-uso"></span> 3. Como Utilizar

1. Dê dois cliques em **Take3.exe**. O painel abre no navegador e o ícone **T3** fica ao lado do relógio.
2. Selecione as pastas da **Base**, da **Origem** e do **Destino**. A escolha fica salva.
3. Confira o nome do projeto e o tipo de comparação sugeridos.
4. Clique em **Gerar Inventário** (ou `Ctrl + Enter`) e abra o relatório. No histórico, um clique na linha abre o relatório dela.
5. Para encerrar, use **Encerrar o Take3** no painel.

Na primeira abertura um **Tour guiado** explica cada botão. Ele pode ser reaberto a qualquer momento.

Sem abrir o painel, também há linha de comando:

```
Take3.exe --inventario "<projeto>" "<pasta base>" "<pasta origem>" "<pasta destino>"
Take3.exe --merge "<projeto>" [--gravar]
```

[Voltar ao Sumário](#sumario)

---

## <span id="4-estrutura"></span> 4. Estrutura da Pasta

```
Take3.exe          programa (único arquivo na raiz)
app/web            painel, modelo do relatório e imagens
app/perfis         regras de cada linguagem (delphi, generico)
app/LEIA-ME.txt    instruções de uso
dados/             configuração, projetos, relatórios e históricos (criado ao usar)
codigo-fonte/      código C# e compilar.bat
```

Só o `Take3.exe` é necessário: a pasta `app` vai dentro dele e é criada ao abrir (o que você alterar nela é mantido).
As pastas `app` e `dados` ficam ocultas no Windows.

[Voltar ao Sumário](#sumario)

---

## <span id="5-linguagens"></span> 5. Outras Linguagens

Hoje o foco é **Delphi**. Para uma linguagem nova, copie uma pasta de `app/perfis` e ajuste o `perfil.json`
(extensões, arquivos gerados, pastas ignoradas, regras de exclusão e gerações). O perfil `generico` compara qualquer
linguagem como texto. Não é preciso recompilar.

[Voltar ao Sumário](#sumario)

---

## <span id="6-compilar"></span> 6. Compilar

Não há nada para instalar: o compilador C# já vem com o .NET Framework 4 do Windows.

```
codigo-fonte\compilar.bat
```

O `Take3.exe` é gerado na raiz. Feche o Take3 antes de compilar.

[Voltar ao Sumário](#sumario)

---

## <span id="7-notas"></span> 7. Notas Importantes

- O inventário **só lê** os fontes. Eles só mudam quando você grava no comparador, no merge do projeto ou em Conferir Adaptações, e o original vai antes para o backup do projeto.
- Funciona 100% local: não usa internet, CDN nem telemetria. A pasta `dados` guarda nomes de arquivos dos seus projetos;
  não a publique nem a envie para terceiros.
- O executável ainda não tem assinatura digital: o Windows (SmartScreen) ou o antivírus pode perguntar na primeira vez.

[Voltar ao Sumário](#sumario)

---

## <span id="8-desenvolvedor"></span> 8. Desenvolvedor

<p align="center">
  <img src="https://www.takeodev.com/files/foto_takeo.png" alt="Fernando Takeo Miyaji" width="140">
</p>

<p align="center"><b>Fernando Takeo Miyaji</b></p>

[Voltar ao Sumário](#sumario)

---

## <span id="9-licenca"></span> 9. Licença

MIT © 2026 **Fernando Takeo Miyaji**

[Voltar ao Sumário](#sumario)

---

## <span id="10-contribuicoes"></span> 10. Contribuições

Pull Requests são sempre Bem Vindos! Mais projetos no [GitHub](https://github.com/takeodev).

[Voltar ao Sumário](#sumario)

<!-- Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99 -->
