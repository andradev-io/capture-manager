import type { Content } from './types'

// Names of buttons and menus stay in English: the app's interface is not translated.
export const pt: Content = {
  meta: {
    title: 'Capture Manager: compartilhe uma janela e continue trocando de aplicativo',
    description:
      'Capture Manager para Windows: escolha as janelas que aceita mostrar e compartilhe uma única janela que acompanha o seu foco. Todo o resto fica fora da chamada.',
  },
  nav: {
    sections: 'Seções',
    how: 'Como funciona',
    features: 'Recursos',
    viewer: 'Viewer web',
    invite: 'Invite',
    privacy: 'Privacidade',
    install: 'Instalar',
    github: 'Capture Manager no GitHub',
    toLight: 'Mudar para o modo claro',
    toDark: 'Mudar para o modo escuro',
    language: 'Idioma',
  },
  hero: {
    titleA: 'Compartilhe uma janela.',
    titleB: 'Continue trocando de app.',
    lede: 'Escolha as janelas que aceita mostrar. Sua audiência vê somente aquela em que você está trabalhando. Todo o resto fica fora da chamada.',
    download: 'Baixar para Windows',
    github: 'Ver no GitHub',
    supportNote: 'Gostou e quer contribuir com o projeto?',
    support: 'Buy me a coffee (me pague um café)',
    note: 'gratuito · licença MIT · Windows 10 e 11',
  },
  sim: {
    desktop: 'Suas janelas · clique numa delas',
    audience: 'O que sua audiência vê',
    picked: 'escolhida',
    notPicked: 'não escolhida',
    focused: 'em foco',
    live: 'Live',
    standby: 'Standby',
    paused: 'Paused',
    pause: 'Pausar o compartilhamento (Ctrl+Alt+P no app)',
    resume: 'Retomar o compartilhamento',
    standbyTitle: 'Nenhuma janela escolhida está em foco',
    standbyText: 'Nada está sendo compartilhado agora. Foque uma das janelas escolhidas e ela aparece aqui.',
    pausedTitle: 'Em pausa',
    pausedText: 'Nada está sendo compartilhado, seja qual for a janela em foco. Retome para voltar a compartilhar.',
    showing: 'Mostrando',
    nothing: 'Nada é mostrado',
  },
  how: {
    title: 'Como funciona',
    lede: 'Prepare antes da chamada. Durante a chamada não há nada para operar.',
    steps: [
      {
        title: 'Escolha as janelas',
        body: 'Selecione numa lista com miniaturas ao vivo ou aplique um perfil salvo. Só essas janelas podem ser mostradas.',
      },
      {
        title: 'Compartilhe uma janela',
        body: 'No Teams, Meet, Zoom ou OBS, compartilhe a janela do Capture Manager (listada como "Captured Window") em vez da tela.',
      },
      {
        title: 'Trabalhe normalmente',
        body: 'Troque de programa à vontade. A janela compartilhada mostra a escolhida em que você está, e nada quando você está em outro lugar.',
      },
    ],
  },
  states: {
    title: 'Três estados que se leem de relance',
    lede: 'O aplicativo sempre diz em qual está. Estas são capturas do aplicativo real.',
    items: [
      { id: 'live', name: 'Live', body: 'Uma janela escolhida está em foco. Sua audiência a vê.', alt: 'Capture Manager no estado Live, mostrando uma janela de slides' },
      { id: 'standby', name: 'Standby', body: 'Há janelas escolhidas, nenhuma em foco. Sua audiência vê um aviso, ou a alternativa que você definiu.', alt: 'Capture Manager no estado Standby: nenhuma janela escolhida em foco' },
      { id: 'paused', name: 'Paused', body: 'Você pressionou Ctrl+Alt+P. Nada é mostrado, seja qual for o foco.', alt: 'Capture Manager no estado Paused' },
    ],
  },
  features: {
    title: 'O que ele faz',
    lede: 'As gravações abaixo são do aplicativo real, usando janelas de demonstração com conteúdo fictício.',
    rows: [
      {
        id: 'focus',
        title: 'Ele acompanha o seu foco',
        body: 'A imagem compartilhada muda conforme você troca de programa. Ao focar algo que não escolheu, a imagem some, ou mantém a última janela escolhida, ou mostra uma janela fixa: você decide.',
        bullets: [
          'Mude a seleção quando quiser, mesmo durante a chamada',
          'Uma janela cujo título deixa de bater com a regra é liberada',
        ],
        media: 'focus.pt.gif',
        alt: 'Duas janelas escolhidas acompanham o foco; uma janela não escolhida não mostra nada',
      },
      {
        id: 'pause',
        title: 'Uma tecla esconde tudo',
        body: 'Ctrl+Alt+P funciona em qualquer programa. Em pausa nada é mostrado, seja qual for o foco, e a pausa vence qualquer opção de "manter visível". Pressione de novo para retomar.',
        bullets: ['Também há um botão no app e um item no menu da bandeja', 'O atalho pode ser trocado ou removido em Settings'],
        media: 'pause.pt.gif',
        alt: 'Ctrl+Alt+P pausa o compartilhamento e depois retoma',
      },
    ],
    moreTitle: 'Também incluído',
    more: [
      {
        title: 'Roda na bandeja',
        body: 'Fechar a janela mantém a captura e o viewer web funcionando. Pode iniciar com o Windows, oculto.',
      },
      {
        title: 'Seu título no seletor de compartilhamento',
        body: 'Dê à janela o nome que quer ver listado no Teams ou no OBS, ou mova-a para uma área de trabalho virtual própria.',
      },
      {
        title: 'Atualiza sozinho',
        body: 'Instalado pelo programa de instalação, ele baixa a versão nova e aplica depois que você sai. Nunca reinicia por conta própria.',
      },
      {
        title: 'Um log que dá para ler',
        body: 'Erros vão para um arquivo local que cita programas e identificadores de janela, nunca títulos de janela.',
      },
    ],
  },
  tour: {
    title: 'Por dentro do aplicativo',
    lede: 'Capturas do aplicativo real. As janelas que aparecem são de demonstração, com conteúdo fictício.',
    rows: [
      {
        id: 'picker',
        title: 'Escolha numa lista ao vivo',
        body: 'Todas as janelas abertas, com miniatura ao vivo. Busque por título ou programa, marque as que aceita mostrar e aplique. A seleção pode mudar a qualquer momento.',
        media: ['picker.png'],
        alt: ['O seletor de janelas com duas das três janelas de demonstração marcadas'],
      },
      {
        id: 'profiles',
        title: 'Salve o conjunto como perfil',
        body: 'Um perfil guarda regras, não janelas: um programa e parte do título. Reinicie o programa e ele é reconhecido de novo; com auto-attach, janelas novas que batem com a regra entram sozinhas.',
        media: ['profile-save.png'],
        alt: ['O diálogo de salvar perfil, com uma regra por janela escolhida'],
      },
      {
        id: 'clean-view',
        title: 'Dê a janela inteira à imagem',
        body: 'Ctrl+H esconde as barras do próprio aplicativo, e a janela compartilhada mostra só a janela escolhida. Maximize, ou mova para uma área de trabalho virtual própria para tirar do caminho.',
        media: ['app-clean-view.png'],
        alt: ['Capture Manager em visão limpa: só a janela capturada aparece'],
      },
      {
        id: 'settings',
        title: 'Configurações num lugar só',
        body: 'O título que a ferramenta de reunião lista, o comportamento na bandeja, início com o Windows, o atalho de pausa e o que a audiência vê enquanto você está numa janela não escolhida. As mudanças valem na hora.',
        media: ['settings-general.png', 'settings-focus.png'],
        alt: ['Configurações, seção General', 'Configurações, seção de quando nada escolhido está em foco'],
      },
    ],
  },
  viewer: {
    title: 'Ou compartilhe uma aba do navegador',
    body: 'A janela exibida também é transmitida para uma página no seu próprio computador, normalmente em http://127.0.0.1:47800/ (o aplicativo mostra o endereço e escolhe outra porta quando essa está ocupada). Abra no Chrome ou no Edge e compartilhe essa aba em vez da janela do aplicativo.',
    bullets: [
      'Codificação H.264 por hardware, com alternativa por software',
      '"Output only" deixa somente a imagem na aba',
      'A pausa também esvazia a página',
    ],
    media: 'web.pt.gif',
    alt: 'A página do viewer web acompanha a janela escolhida em foco',
    measuredTitle: 'Atraso medido',
    measuredNote:
      'Da pintura da janela até o quadro decodificado no navegador. Uma única máquina (RTX 5060 Ti, monitor de 164 Hz) e uma imagem de teste simples: não é promessa para a sua. Método e limites estão no repositório.',
    columns: ['Fonte', 'Mediana'],
    rows: [
      { label: 'Janela 720p', value: '12 ms' },
      { label: 'Janela 1080p', value: '14 a 16 ms' },
      { label: 'Janela 4K', value: '19 ms' },
      { label: 'Taxa de quadros', value: '82 a 84 fps' },
    ],
  },
  invite: {
    title: 'Invite: compartilhar por link',
    lede: 'Clique em Invite para gerar um link. Cada pessoa que abre o link digita um nome, e você permite ou nega a entrada no aplicativo. Quem for aprovado vê no navegador o que o aplicativo mostra, em branco durante a pausa.',
    previewLabel: 'Prévia',
    previewTitle: 'Ainda é uma prévia',
    previewBody:
      'O Invite faz parte do aplicativo desde a v1.0.0, a primeira versão estável. Ele ainda está em construção e em testes; pode haver arestas.',
    bullets: [
      'A imagem vai diretamente do seu computador para o do espectador, criptografada (WebRTC).',
      'Nada escuta nem se conecta antes de você clicar em Invite.',
      'Stop sharing encerra todos os espectadores e o link.',
      'Sem áudio, chat, contas nem gravação.',
      'Na conexão direta, você e cada espectador aprovado veem o endereço IP público um do outro.',
    ],
    licenceTitle: 'Aviso de licença',
    licenceBody:
      'O Invite usa a biblioteca SIPSorcery. A licença dela é BSD-3-Clause com uma restrição adicional sobre uso, modificação e distribuição em uma região específica, que o restante do Capture Manager não tem. Vale para quem usa ou redistribui uma versão que contém o Invite.',
    licenceLink: 'Leia o texto completo em THIRD-PARTY-NOTICES.md',
  },
  privacy: {
    title: 'O que ele nunca faz',
    lede: 'A razão de existir é não vazar nada. Estas regras valem em todo o produto.',
    never: 'Nunca',
    items: [
      {
        title: 'captura uma janela que você não escolheu',
        body: 'Janelas não escolhidas não são escondidas depois da captura: elas simplesmente não são capturadas.',
      },
      {
        title: 'envia a imagem para outra máquina',
        body: 'O viewer web escuta só no endereço de loopback. Quem compartilha a janela é a sua ferramenta de reunião.',
      },
      {
        title: 'grava títulos de janela no log',
        body: 'O log identifica uma janela pelo nome do programa e pelo identificador.',
      },
      {
        title: 'relata mais do que você vê',
        body: 'O relato de problema já preenchido leva a versão do aplicativo e a do Windows (o navegador, quando enviado pelo viewer web), nada mais.',
      },
      {
        title: 'esconde a busca por atualizações',
        body: 'Depois de iniciar, o aplicativo instalado pergunta ao GitHub se existe uma versão mais nova, e o GitHub vê o seu endereço IP. A partir da v1.0.0, uma opção em Settings desliga isso.',
      },
    ],
  },
  install: {
    title: 'Instalar',
    lede: 'Instala para o usuário atual, sem direitos de administrador. Nada mais para instalar: o aplicativo já traz o runtime do .NET.',
    download: 'Baixar o instalador',
    portable: 'Zip portátil',
    signingNote: 'O instalador tem assinatura de código. O certificado é novo, então o Windows ou o navegador ainda podem pedir confirmação por algum tempo.',
    packagesTitle: 'Com um gerenciador de pacotes',
    packagesLede: 'O mesmo instalador, obtido por um comando.',
    packages: {
      chocolatey: {
        note: 'Aprovado no repositório da comunidade do Chocolatey em 2026-12-15.',
      },
      winget: {
        status: 'Ainda não disponível',
        note: 'Enviado ao repositório do winget e aguardando revisão. O comando funciona depois que o pacote for aceito.',
      },
    },
    signing: 'Os downloads são assinados desde a v1.0.0.',
    signingLink: 'Code signing policy',
    requirementsTitle: 'Requisitos',
    requirements: [
      'Windows 10 versão 2004 ou superior, 64 bits',
      'No Windows 11 24H2 ou superior a captura usa a taxa de atualização completa do monitor',
      'Viewer web: Chrome ou Edge recente',
    ],
    shareTitle: 'Primeira chamada',
    shareSteps: [
      'Abra o Capture Manager e clique em Windows para escolher o que deseja expor.',
      'Na ferramenta de reunião, compartilhe a janela do Capture Manager, listada como "Captured Window".',
      'Apresente. Pressione Ctrl+Alt+P sempre que precisar esconder tudo.',
    ],
    obsTitle: 'OBS',
    obsBody:
      'Adicione uma fonte Captura de Janela, selecione a janela do Capture Manager (listada como "Captured Window") e, em Método de Captura, escolha Windows Graphics Capture. Com os outros métodos o OBS mostra uma janela vazia.',
    sourceTitle: 'A partir do código',
    sourceNote: 'Requer o SDK do .NET 10 e o Node 22.',
  },
  faq: {
    title: 'Perguntas',
    items: [
      {
        question: 'Por que não compartilhar uma única janela no Teams?',
        answer:
          'Isso prende a audiência a uma janela só. O Capture Manager dá uma janela compartilhada cujo conteúdo acompanha você pelos programas que escolheu.',
      },
      {
        question: 'O que a audiência vê quando abro algo privado?',
        answer:
          'Por padrão, um aviso de que nenhuma janela escolhida está em foco. Você pode, em vez disso, manter a última janela escolhida na tela ou sempre cair numa janela definida por você.',
      },
      {
        question: 'Ele grava ou envia alguma coisa?',
        answer: 'Não. Ele mostra uma imagem ao vivo na própria janela e, se você usar, numa página no seu próprio computador.',
      },
      {
        question: 'Funciona no macOS ou no Linux?',
        answer: 'Não. Ele depende do Windows Graphics Capture.',
      },
    ],
  },
  footer: {
    by: 'Capture Manager by andradev.io',
    source: 'Código',
    releases: 'Versões',
    issues: 'Relatar um problema',
    license: 'Licença MIT',
    docs: 'Documentação',
    signing: 'Code signing policy',
    privacy: 'Privacidade',
    supportNote: 'O Capture Manager é gratuito e de código aberto. Um café ajuda a manter o projeto vivo.',
    support: 'Me pague um café',
  },
  copy: { copy: 'Copiar', copied: 'Copiado', enlarge: 'Abrir em tamanho real', enlargeStill: 'Abrir em tamanho real' },
}
