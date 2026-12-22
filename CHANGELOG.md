<!-- Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde -->
# Changelog Take3 (by Takeo)

## Alterações Futuras

- [Add] Perfis de outras linguagens (C#, Dart...) em "_app\perfis_" quando houver uso.

## 2.1.0 (em desenvolvimento)

- [Improve] Relatório com o mesmo layout do painel: barra lateral de navegação, tema claro e escuro, "_Baixar CSV_" e "_Voltar ao Painel_".
- [Add] Tour guiado do relatório, com abertura no primeiro acesso e reabertura em "_Tour guiado_".
- [Improve] Relatório abre na mesma aba do painel ("~~_nova aba_~~" => "_mesma aba_").
- [Improve] Tour: caixa sempre dentro da tela, botões dentro da caixa, destaque acompanha a rolagem e borda branca com anel roxo.
- [Improve] Motor do tour compartilhado entre painel e relatório ("_app\web\tour.js_").
- [Improve] "_Fora da comparação_" já vem marcado com tudo que é desnecessário (".zip", ".rar", ".7z", ".bak", ".tmp", ".old", ".log" etc.).
- [Improve] "_Somente pacote_" com exemplo visual de quais arquivos entram e quais ficam fora.
- [Add] Projetos: renomear, arquivar, restaurar e excluir pelo menu "_..._" da barra lateral.
- [Add] Regras de exclusão novas aparecem marcadas também em projetos já existentes ("_regrasVistas_").
- [Improve] Pastas "_app_" e "_dados_" ocultas no Windows.
- [Improve] Nova identidade visual "_T3_" (ícone em degradê violeta e ciano), legível em 16 px.
- [Fix] Etiqueta "_Sugerido_" sobrepunha o título do tipo de comparação.
- [Fix] Coluna "_Arquivo_" do relatório estreita demais, com quebra em muitas linhas.
- [Remove] Botões "_Abrir relatório_", "_Abrir pasta de resultados_" e "_Arquivos de merge_" e a rota "**abrir**" do servidor.
- [Improve] Take3 separado em projeto próprio ("_README.md_", "_CHANGELOG.md_" na raiz, licença MIT).
- [Improve] Painel redesenhado: barra lateral de projetos, fluxo em 3 passos e barra fixa de ação com andamento.
- [Improve] Cartões "_Base_", "_Origem_" e "_Destino_" com validação visual da pasta (geração, linguagem e arquivos).
- [Improve] "_Tipo de comparação_" em cartões explicados ("_Migração entre gerações_" e "_Comparação de versões_") com sugestão automática.
- [Improve] Títulos e subtítulos do painel e do relatório com iniciais maiúsculas, exceto palavras de ligação.
- [Improve] Textos do programa sem citar produtos específicos.
- [Add] Tema claro e escuro, salvo em "_dados\config.json_".
- [Add] Tour guiado no primeiro acesso, reabrível por "_Tour guiado_".
- [Add] "_Fora da comparação_" em caixas de seleção por linguagem ("_regrasExclusao_" no "_perfil.json_") e campo de outros padrões.
- [Add] Atalho "_Ctrl + Enter_" para gerar o inventário.
- [Add] Parâmetro de saída em "**compilar.bat**".
- [Fix] Plural de "_execução_" na lista de projetos ("~~_execuçãoões_~~" => "_execuções_").
- [Remove] "**excluirPadrao**" do "_perfil.json_" ("~~_excluirPadrao_~~" => "_regrasExclusao_").

## 2.0.0

- [Add] "**Take3.exe**" (.NET Framework do Windows): roda em qualquer micro, sem instalar nem configurar.
- [Add] Painel no navegador com servidor interno só local ("_127.0.0.1_"), sem janela de prompt.
- [Add] Ícone "_T3_" na bandeja e botão "_Encerrar o Take3_" no painel para desligar o servidor.
- [Add] Seleção das três pastas pela janela do Windows ou digitando; a última escolha fica salva.
- [Add] Identificação automática do projeto, da linguagem e da geração (Delphi 6 ou 13) de cada pasta.
- [Add] Dados por projeto em "_dados\projetos\<projeto>_": resultados, histórico, configuração e merge.
- [Add] Histórico no painel com botões para abrir o relatório e o CSV de cada execução.
- [Add] Perfis de linguagem em "_app\perfis_" ("_delphi_" e "_generico_"), sem recompilar.
- [Add] Guia de adaptação por projeto ("_guia-adaptacao.html_"); sem guia, a seção some do relatório.
- [Add] Linha de comando "_--inventario_" para automação.
- [Add] Coluna "_Metodo_" no histórico e aviso na evolução quando o anterior usou o método antigo.
- [Improve] Comparação e junção em 3 vias próprias: "~~_Git_~~" => "_diff mínimo_" (igual ao "_git diff --minimal_").
- [Improve] Inventário em segundos (antes, minutos).
- [Improve] Caminhos salvos também relativos à pasta do Take3, para reencontrar os fontes em outro micro.
- [Improve] Geração do Delphi decidida por pontos (telas "_.xfm_" ou "_.fmx_" pesam mais que "_.dproj_").
- [Remove] "**take3.ps1**" e a dependência de PowerShell e Git.

<!-- Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99 -->
