# Batuta

Cole uma partitura do Virtual Piano, aperte F8 e o Batuta toca a música para você dentro do jogo.

**[Baixar o Batuta.exe](https://github.com/matheusbatista1/batuta/releases/latest/download/Batuta.exe)** · [Read in English](./README.md)

<p align="center">
  <img src="docs/screenshots/library.png" width="270" alt="A lista de músicas, com o passo a passo da primeira vez">
  <img src="docs/screenshots/player.png" width="270" alt="Uma música tocando, com a nota atual acesa na partitura">
  <img src="docs/screenshots/falling-notes.png" width="270" alt="A mesma música com as notas caindo sobre o teclado">
</p>

## Por que existe

Nos jogos de piano do Roblox, cada tecla do piano é uma tecla do seu teclado, e uma música é uma sequência enorme de letras, a partitura do Virtual Piano. Tocar isso na mão exige um treino que quase ninguém tem. Eu fiz um macro pequeno para tocar essas partituras por mim, quem viu pediu uma cópia, e o Batuta é esse macro refeito como um aplicativo que qualquer pessoa consegue usar: cole a partitura, escolha a música e mande tocar.

## Como baixar

1. Baixe o [`Batuta.exe`](https://github.com/matheusbatista1/batuta/releases/latest/download/Batuta.exe) da versão mais recente. É um arquivo só, com cerca de 285 KB. Não tem instalador nem mais nada para baixar.
2. Deixe o arquivo onde quiser (pode ser na área de trabalho) e abra.
3. Na primeira vez, o Windows pode mostrar o aviso "O Windows protegeu o computador", porque o arquivo é novo e não é assinado por uma empresa. Clique em **Mais informações** e depois em **Executar assim mesmo**. Cada versão traz o SHA-256 do arquivo, para quem quiser conferir o download.

O Batuta funciona no Windows 10 (versão 1903 ou mais nova) e no Windows 11, com o .NET Framework que já vem no Windows. Suas músicas e ajustes ficam em `%AppData%\Batuta`. Para remover o Batuta, apague o exe e essa pasta.

## Como tocar

1. Escolha uma música da lista, ou clique em **Nova** e cole uma partitura.
2. Abra o piano dentro do jogo.
3. Aperte **F8** para tocar e **F7** para parar. Os dois atalhos funcionam com o jogo na frente, e você pode trocar as teclas nos ajustes.

O Batuta já vem com quatro músicas de exemplo, para você testar na hora.

Se nada tocar:

- Veja a janela que aparece embaixo, no player. Tem que ser a do seu jogo; clique no nome para escolher outra.
- O piano do jogo precisa estar aberto e pronto para receber o teclado.
- Se o jogo estiver aberto como administrador, abra o Batuta como administrador também. O Windows não deixa um programa comum apertar teclas em um programa aberto como administrador.
- No modo segundo plano, volte para o modo padrão nos ajustes. Nem todo jogo aceita teclas assim.

## O que ele faz

- **Lê a partitura do jeito que ela vem.** Copie de um site e cole: letras, `[acordes]`, pausas e tudo mais.
- **Três níveis por música.** Guarde a versão fácil, a média e a difícil no mesmo card. O nível aparece como uma, duas ou três barrinhas, porque cada site chama a dificuldade de um jeito.
- **Um card que mostra o que você vai tocar:** artista, gênero, quantidade de notas, duração, BPM, quantas teclas são apertadas juntas e de onde veio a partitura.
- **Veja a música tocando.** Acompanhe a partitura com a nota atual acesa, ou troque para as notas caindo sobre o teclado.
- **Comece de qualquer ponto.** Clique em uma nota da partitura ou em um ponto da linha do tempo, e a música começa dali.
- **Mudança de velocidade no meio da música.** Escreva `{bpm 90}` no ponto em que a música desacelera, ou deixe o editor escrever no lugar do cursor.
- **Velocidade na hora.** Acelere ou desacelere de 5 em 5% enquanto toca, e salve a velocidade nova na música se gostar.
- **BPM, transposição e sustain em cada nível,** todos opcionais. O Batuta já toca as notas transpostas, então o piano do jogo fica em 0.
- **Só digita dentro do jogo.** O Batuta encontra o Roblox sozinho, ou você escolhe a janela do jogo em uma lista. Se você clicar fora do jogo, a música espera, e nenhuma nota vai parar no chat ou no navegador. Voltou para o jogo, ela continua da mesma nota.
- **Modo compacto.** Uma barra que fica por cima do jogo, com tocar, parar e as notas, para o jogo continuar visível. Ela pode ficar translúcida.
- **Segundo plano (experimental).** Envia as notas para a janela do jogo enquanto você usa outras janelas. Depende do jogo: muitos ignoram teclas quando não estão na frente, e ainda não foi confirmado no Roblox.
- **Importar e exportar.** Arraste arquivos `.txt` para a janela; o nível e a transposição são lidos de nomes como `Nome da música hard -2.txt`. Exporte uma música para mandar para alguém. As partituras do PianoMacro, a primeira versão deste aplicativo, entram do mesmo jeito.
- **Feito para quem não é técnico.** Todo campo e todo ajuste tem uma legenda dizendo para que serve e quando faz diferença. Tema escuro e tema claro.

<p align="center">
  <img src="docs/screenshots/editor.png" width="270" alt="O editor de música, com uma legenda embaixo de cada campo">
  <img src="docs/screenshots/light-theme.png" width="270" alt="O player no tema claro">
</p>
<p align="center">
  <img src="docs/screenshots/compact-bar.png" width="400" alt="O modo compacto com uma música tocando">
</p>

## Como escrever uma partitura

| Você escreve | O que toca |
| --- | --- |
| `asdf` | Notas bem rápidas, uma atrás da outra |
| `a s d f` | Uma nota a cada espaço |
| `a\|s` ou `a-s` | Uma pausa; cada `\|` ou `-` a mais aumenta a pausa |
| `[asd]` | Notas tocadas juntas |
| `{bpm 140}` | A velocidade a partir desse ponto |
| `{transpose 2}` | A transposição a partir desse ponto |
| `# refrão` | Uma linha de comentário |

Letras maiúsculas e `! @ $ % ^ * (` são as teclas pretas. A referência completa, em inglês, está em [docs/sheet-format.md](./docs/sheet-format.md).

## Bom saber

- **Respeite as regras.** Alguns jogos e servidores não permitem tocar com ajuda de programas. Veja as regras de onde você joga e respeite.
- **Projeto independente.** O Batuta não é afiliado à Roblox Corporation nem ao Virtual Piano. Esses nomes pertencem aos seus donos.
- **A partitura é de quem transcreveu.** O Batuta só traz as quatro músicas de exemplo, todas de domínio público e arranjadas para este projeto. Quando adicionar uma partitura de um site, dê o crédito no campo "Fonte da partitura".
- **Nada sai do seu computador.** Sem conta, sem coleta de dados, sem acesso à internet. O Batuta lê e grava arquivos de texto em `%AppData%\Batuta` e aperta teclas. Ele não se atualiza sozinho: as versões novas ficam na [página de versões](https://github.com/matheusbatista1/batuta/releases).

## Para quem programa

O Batuta é feito em C# com WPF, sobre o .NET Framework 4.8 que já vem no Windows, e compila com o MSBuild que também já vem no Windows. Não precisa instalar SDK, Visual Studio nem pacotes:

```bat
git clone https://github.com/matheusbatista1/batuta.git
cd batuta
build.cmd
test.cmd
```

A arquitetura, os testes e o fluxo de contribuição estão descritos em inglês no [README.md](./README.md), no [CONTRIBUTING.md](./CONTRIBUTING.md) e no `CLAUDE.md`. Issues e PRs são bem-vindos, em português ou em inglês.

## Créditos

Feito por [Matheus Batista](https://github.com/matheusbatista1).

- As músicas de exemplo são de domínio público e foram arranjadas para este projeto: Ode à Alegria e Für Elise, de Beethoven, Jingle Bells, de James Pierpont, e Brilha, Brilha, Estrelinha.
- A notação das partituras é a que o [Virtual Piano](https://virtualpiano.net) tornou popular.
- Os ícones da interface vêm das fontes Segoe Fluent Icons e Segoe MDL2 Assets, instaladas com o Windows. O ícone do aplicativo é desenhado por `tools/make-icon.ps1`.

## Licença

[MIT](./LICENSE). Copyright (c) 2026 Matheus dos Santos Batista.
