# Antomancy

Simulação de ninho de formigas em Godot 4.6 (C#), visão de cima. O jogador só altera o ambiente; as formigas decidem sozinhas.

## Rodar
Abra a pasta no Godot 4.6 .NET, compile (Build) e rode `scenes/Main.tscn`.

## Configuração
Painel "SimConfig" no editor: ative em Projeto > Configurações do Projeto > Plugins (SimConfig Editor); ele aparece no painel inferior, em abas por seção, com botão Salvar.
Todos os números ficam em `SimConfig` (Resource). Abra `config/sim_config.tres` e edite no Inspector, incluindo as faixas ideais por entidade (ovo, larva, pupa, rainha, adulta). Valores padrão são neutros/zero: o design define os números.

## Estado
Esqueleto: mapa, difusão de índices, clima cíclico, feromônios com decaimento, aranha emboscadora, rainha, doença e escolha de ação por vontade. Ações das formigas implementadas (forragear, carregar, alimentar, cavar, limpar, mover cria, combater; investigar = nada). Faltam: objetos do jogador (UI), eventos de inseto/carcaça, cemitério.
