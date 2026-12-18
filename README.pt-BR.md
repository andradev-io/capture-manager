<div align="center">

<a href="https://buymeacoffee.com/andradev.io"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-ffdd00?style=for-the-badge&logo=buymeacoffee&logoColor=black" alt="Buy Me a Coffee"></a>

Se você apoia meu trabalho e quer me incentivar a continuar desenvolvendo ferramentas open source úteis, considere [me pagar um café](https://buymeacoffee.com/andradev.io) e também deixe uma estrela no GitHub. ⭐

</div>

# Capture Manager

[English](README.md) | **Português**

Compartilhe uma janela em vez da tela inteira, e continue trocando de aplicativo.

Você escolhe as janelas que aceita mostrar. O Capture Manager exibe, dentro da própria janela, somente a janela escolhida que está em foco no momento. No Teams, Meet, OBS ou em qualquer outra ferramenta você compartilha a janela do Capture Manager: o que você não escolheu nunca chega à sua audiência.

![Duas janelas escolhidas acompanham o foco; uma janela não escolhida não mostra nada](docs/images/focus.pt.gif)

Por [andradev.io](https://andradev.io/). Somente Windows. A interface do aplicativo está em inglês.

## Recursos

- **Escolha as janelas** em uma lista com miniaturas ao vivo; mude a seleção quando quiser.
- **Acompanha o seu foco**: a janela exibida muda conforme você troca de aplicativo. Ao focar algo que não escolheu, a audiência vê uma mensagem, a última janela escolhida ou uma janela fixa (você decide).
- **Pausa** (botão, menu da bandeja ou atalho global, `Ctrl+Alt+P` por padrão): esconde tudo de uma vez até você retomar.
- **Perfis**: salve um conjunto de janelas como regras (programa + título) e recupere depois. Um programa reiniciado é reconhecido de novo sozinho.
- **Viewer web**: a janela exibida também é transmitida para uma página em `http://127.0.0.1:47800/` no mesmo computador, para você compartilhar uma aba do navegador em vez da janela do aplicativo.
- **Roda na bandeja**: fechar a janela mantém a captura e o viewer web funcionando. Início com o Windows opcional.
- **Visão limpa** (`Ctrl+H`): esconde as barras do próprio aplicativo, e a audiência vê só a janela capturada.
- Título personalizado da janela no seletor de compartilhamento e opção de movê-la para uma área de trabalho virtual própria.
- Atualiza-se sozinho quando instalado pelo programa de instalação.

## Requisitos

- Windows 10 versão 2004 ou superior, 64 bits. No Windows 11 24H2 ou superior a captura usa a taxa de atualização completa do monitor.
- Nada mais para instalar: o aplicativo já traz o runtime do .NET.
- Viewer web: Chrome ou Edge recente.

## Instalação

Baixe `andradev-io.capture-manager-win-Setup.exe` da [versão mais recente](https://github.com/andradev-io/capture-manager/releases/latest) (a v1.0.0 é a primeira versão estável) e execute. A instalação é feita para o usuário atual, sem direitos de administrador, e o aplicativo se atualiza sozinho para as versões estáveis seguintes. O instalador é assinado digitalmente (o Windows mostra como editor o nome do titular do certificado, emitido pela Certum). O certificado é novo; por isso o navegador ou o SmartScreen do Windows ainda podem dizer por algum tempo que o arquivo "não é baixado com frequência": isso é reputação de download, não um problema na assinatura.

`andradev-io.capture-manager-win-Portable.zip`, na mesma versão, roda sem instalar.

Com o Chocolatey: `choco install capture-manager`. O pacote foi aprovado no repositório da comunidade do Chocolatey em 2026-12-15.

O pacote para winget (`andradev-io.capture-manager`) foi enviado em 2026-12-14 e aguarda revisão; `winget install andradev-io.capture-manager` só funciona depois que ele for aceito.

### Code signing policy (política de assinatura de código)

As versões têm assinatura de código desde a v1.0.0 (2026-12-14), com um certificado Certum Open Source Code Signing válido até 2027-12-09. A pré-versão v1.0.0-rc3 também é assinada; a v1.0.0-rc1 não. A política está em [CODE_SIGNING.md](CODE_SIGNING.md) (em inglês); o que o programa envia a outros sistemas está em [PRIVACY.md](PRIVACY.md) (em inglês).

## Como usar

1. Abra o Capture Manager e clique em **Windows** para escolher o que deseja expor.
2. Na ferramenta de reunião ou de transmissão, compartilhe a janela chamada **Captured Window** (o nome pode ser alterado em Settings).
3. Trabalhe normalmente. A audiência vê a janela escolhida que estiver em foco.

### Pausa

Pressione `Ctrl+Alt+P` em qualquer programa (ou use o botão de pausa ou o menu da bandeja) para esconder tudo de uma vez. Em pausa nada é exibido, seja qual for a janela em foco. Pressione de novo para retomar. O atalho pode ser alterado em Settings > General.

![Ctrl+Alt+P pausa o compartilhamento e depois retoma](docs/images/pause.pt.gif)

### OBS

Adicione uma fonte **Captura de Janela**, selecione a janela do Capture Manager e, em **Método de Captura**, escolha **Windows Graphics Capture** (Windows 10 1903 ou superior). Com os outros métodos o OBS mostra uma janela vazia.

### Viewer web

Abra `http://127.0.0.1:47800/` no Chrome ou no Edge (use `127.0.0.1`, não `localhost`) e compartilhe essa aba. Se essa porta não puder ser aberta no seu computador, o aplicativo usa outra e mostra o endereço na barra de status e em Settings > Web viewer. **Output only** deixa somente a imagem na aba. O endereço responde apenas neste computador.

![A página do viewer web acompanha a janela escolhida em foco](docs/images/web.pt.gif)

### Invite (prévia)

Uma prévia, ainda em construção e em testes; incluída desde a v1.0.0. Clique em **Invite** para gerar um link; quem abre o link digita um nome e pede para entrar, e você escolhe **Allow** ou **Deny** para cada pessoa no aplicativo. Quem for aprovado vê no navegador o que o aplicativo mostra (em branco durante a pausa), enviado diretamente do seu computador para o dela, criptografado (WebRTC). Nada escuta nem se conecta antes de você clicar em Invite, e **Stop sharing** encerra todos os espectadores e o link.

- Na conexão direta, você e cada espectador aprovado veem o endereço IP público um do outro.
- O recurso precisa de um pequeno serviço de handshake que repassa a preparação da conexão entre o aplicativo e o navegador (nunca a imagem). Esse serviço roda em `cm.wk.andradev.io` (código em `src/Remote/invite-worker`); até agora foi testado com um único compartilhamento real.
- Administradores podem remover o recurso: registro `HKLM\SOFTWARE\Policies\andradev-io\capture-manager`, DWORD `DisableInvite` = `1`.
- **Aviso de licença.** O Invite usa a biblioteca SIPSorcery. A licença dela é BSD-3-Clause com uma restrição de uso adicional que o restante do Capture Manager não tem. A restrição vale para quem usa ou redistribui uma versão que contém o Invite. A seção 2 da licença diz (texto original, em inglês):

  > This software **must not be used** to further the apartheid policies of the state of Israel. Use, modification, or distribution **inside** Israel and the Occupied Territories is not permitted until the demands of the Boycott, Divestment and Sanctions (BDS) movement have been met:
  >
  > * Israel has ended the occupation and colonization of all Arab lands occupied in 1967 and dismantled the Wall;
  > * Arab-Palestinian citizens of Israel have been granted full equality; and
  > * Palestinian refugees have obtained the right to return to their homes and properties as stipulated in UN Resolution 194.

  Em resumo: o texto acima proíbe o uso para promover as políticas citadas e o uso, a modificação ou a distribuição dentro de Israel e dos Territórios Ocupados até que as condições listadas sejam cumpridas. O texto completo da licença, incluindo os termos para as demais regiões, está em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Privacidade

- Somente as janelas que você escolheu são capturadas, e só enquanto estão em foco (ou enquanto você optou por manter uma visível).
- O viewer web escuta no endereço de loopback; nada é enviado para outra máquina.
- O aplicativo instalado consulta o GitHub em busca de atualizações depois de iniciar. Settings > "Check for updates automatically" desliga isso. A lista completa do que é enviado, e quando: [PRIVACY.md](PRIVACY.md) (em inglês).
- O arquivo de log (Settings > About > Open logs folder) registra nomes de programas e identificadores de janela, nunca títulos de janela.

## Problemas

Settings > About > **Report an issue** abre uma issue no GitHub já preenchida com a versão do aplicativo e do Windows. Anexe o log se ajudar.

## Compilar a partir do código

Requer o SDK do .NET 10 e o Node 22 (o build compila o viewer web).

```bash
dotnet build src/CaptureManager.sln
dotnet test  src/CaptureManager.sln
dotnet run --project src/Presentation/CaptureManager.App
```

`-p:SkipWebBuild=true` compila sem o Node; o aplicativo funciona, mas a página do viewer web não é servida.

Sugestões e pull requests são bem-vindos.

As animações acima são gravadas com `.claude/scripts/demo-recorder`, usando janelas de demonstração com conteúdo fictício.

## Apoie

O Capture Manager é gratuito e de código aberto. Se ele for útil para você, [me pague um café](https://buymeacoffee.com/andradev.io).

## Licença

[MIT](LICENSE)
