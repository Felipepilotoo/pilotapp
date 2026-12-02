# PilotApp — Telemetria & Spotter para Le Mans Ultimate

App de telemetria com spotter por voz, inspirado no LMU Driver.
Configuração pensada para: **Acer Agon 34" (ultrawide 21:9) + PXN VD4 + aro GT One**.

## O que ele faz

**Painel ao vivo (só o seu carro)**
- Marcha, velocidade, RPM com luzes de troca, limitador
- Tempo da volta atual, delta em relação ao seu recorde pessoal, última volta, melhor da sessão, setores
- Combustível: consumo médio por volta, quantas voltas dá, quanto falta para terminar a corrida, tempo restante
- Pneus: temperatura da banda (esquerda/centro/direita), pressão (kPa/psi), vida e temperatura dos freios
- Pedais, ângulo do volante, torque na coluna de direção (ajuda a evitar clipping do FFB na VD4)
- Água, óleo, balanço de freio, dano, clima, bandeiras e penalidades

**Spotter por voz (voz pt-BR "Maria" do Windows)**
- "Carro à esquerda" / "Carro à direita" / "Três lado a lado, você no meio" / "Livre"
- "Ainda aí" quando a disputa lado a lado continua
- Aviso de carro mais rápido chegando (ex.: "Hypercar chegando pela esquerda"), útil no multiclasse
- Bandeira azul, amarela no setor / no próximo setor, amarela geral (FCY) e bandeira verde
- "Limitador!" se você entrar no pit lane sem o limitador
- Tempo de cada volta sua e aviso de combustível baixo

**Voz de uma pessoa de verdade (aba Vozes)**
- Grave a sua voz, ou a de um amigo, para cada frase do spotter (são 25 frases). Também dá para importar um arquivo .wav ou .mp3.
- O app corta o silêncio do começo e do fim sozinho e ajusta o volume, para o aviso sair na hora.
- Frases sem gravação continuam na voz do Windows. Tempos de volta e diferenças ("mais 0,4") têm números e
  sempre usam a voz do Windows. Se quiser ouvir só gravações, desligue "Falar o tempo de cada volta" na aba Spotter.
- Os áudios ficam em `Documentos\PilotApp\vozes` (um arquivo por frase). Para passar a voz para outro PC, é só copiar essa pasta.

**Overlays sobre o jogo (cada um separado: liga/desliga, tamanho e posição próprios)**
- Radar do spotter, que aparece só quando tem carro perto
- Luzes de troca: os LEDs de rotação piscam em azul com "TROCA!" na hora de passar a marcha
- Gráfico dos pedais: linha do acelerador e do freio nos últimos 6 segundos
- Pedais: barras do acelerador e do freio
- Volante e velocidade: um círculo que gira junto com o volante, com a velocidade no meio
- Marcha, que fica azul na hora de trocar
- Combustível: tanque, gasto nesta volta e na última, média, para quantas voltas dá e quanto falta para terminar
- Delta: diferença para o seu recorde, última volta e combustível
- **Desligar todos de uma vez** (para usar outro aplicativo): clique em "Overlays ligados" no topo da janela, use
  "Desativar todos" / "Ativar todos" na aba Overlays, ou aperte **Ctrl+Shift+O** em qualquer aplicativo.
  Quando você liga de novo, cada overlay volta como você tinha deixado.
- Tudo isso se ajusta na aba **Overlays**. Para mudar de lugar, clique em "Posicionar overlays", arraste cada um
  e clique em "Concluir posicionamento"

**Gráficos e voltas**
- Acelerador, freio, volante e velocidade dos últimos 20 s
- Comparação da última volta com o seu recorde (velocidade e delta ao longo da volta)
- Histórico das suas voltas, volta ideal e consistência. Tudo fica salvo em `Documentos\PilotApp`

## O que ele NÃO faz (regras do LMU)
- **Não mostra classificação, posições, gaps, nomes nem tempos de outros pilotos.** O app nem lê esses dados.
  Dos outros carros, usa apenas posição, velocidade e classe, que é o mínimo que o spotter precisa.
- **Só lê** a memória compartilhada oficial do plugin que vem com o jogo. Não escreve nada no jogo, não injeta
  comandos, não usa macros e não mexe nos arquivos do jogo (exceto o botão opcional "Ativar plugin", explicado abaixo).
- Funciona como o CrewChief, o SimHub e o próprio LMU Driver.

## Instalação

1. Dê dois cliques em `build.bat`. Ele usa o compilador que já vem no Windows, então não precisa instalar nada.
   O app é gerado em `bin\PilotApp.exe`.
2. Ative o plugin de telemetria do LMU (só precisa fazer uma vez):
   - Abra o PilotApp, vá em **Configurações** e clique em **Ativar plugin**, com o LMU fechado. **ou**
   - Faça à mão: edite `...\steamapps\common\Le Mans Ultimate\UserData\player\CustomPluginVariables.json`
     e, no bloco `"rFactor2SharedMemoryMapPlugin64.dll"`, deixe `" Enabled": 1`.
   - Se o arquivo `Plugins\rFactor2SharedMemoryMapPlugin64.dll` não existir na pasta do jogo, baixe-o no
     repositório *rF2SharedMemoryMapPlugin* (TheIronWolf, GitHub) e copie para a pasta `Plugins`.
3. No LMU, coloque o vídeo em **Sem bordas (Borderless)**. Em tela cheia exclusiva os overlays não aparecem.
4. Abra o PilotApp (antes ou depois do jogo) e vá para a pista. O status fica verde: "LMU conectado".

Para testar sem o jogo, clique em **Modo demonstração** no canto superior direito, ou rode `PilotApp.exe --demo`.

## Dicas para o seu equipamento
- **PXN VD4 (4 Nm):** na aba Pedais/volante, o indicador de torque fica vermelho quando chega perto do pico.
  Se ele fica vermelho o tempo todo nas curvas, baixe a força do FFB do carro no LMU para não perder detalhes (clipping).
- **Rotação:** deixe 900° no software da PXN e use a rotação automática por carro no LMU. A aba Configurações mostra
  a rotação do carro atual.
- **Ultrawide 3440×1440:** o radar fica por padrão no centro, um pouco abaixo da linha do horizonte, e o HUD de
  delta fica no alto da tela. As duas posições podem ser mudadas.

## Se o radar estiver espelhado
Se o carro que está à sua esquerda aparecer à direita, marque **"Inverter esquerda/direita"** na aba Spotter.

## Arquivos
- `Documentos\PilotApp\config.ini`: configurações
- `Documentos\PilotApp\voltas.csv`: todas as suas voltas (abre no Excel)
- `Documentos\PilotApp\melhores\`: traçado do seu recorde por pista/carro, usado no delta
- `Documentos\PilotApp\vozes\`: suas gravações das frases do spotter
- `Documentos\PilotApp\erros.log`: registro de erros, se houver
