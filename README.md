# Antomancy

Simulação de ninho de formigas em Godot 4.6 (C#), visão de cima. O jogador só altera o ambiente; as formigas decidem sozinhas.

## Rodar
Abra a pasta no Godot 4.6 .NET, compile (Build) e rode `scenes/Main.tscn`.

## Configuração
Todos os números ficam em `SimConfig` (Resource). Crie `config/sim_config.tres` (Novo Resource > SimConfig) e edite no Inspector, incluindo as faixas ideais por entidade (ovo, larva, pupa, rainha, adulta). Valores padrão são neutros/zero: o design define os números.

## Estado
Esqueleto: mapa, difusão de índices, clima cíclico, feromônios com decaimento, aranha emboscadora, rainha, doença e escolha de ação por vontade. Ações das formigas implementadas (forragear, carregar, alimentar, cavar, limpar, mover cria, combater; investigar = nada). Faltam: objetos do jogador (UI), eventos de inseto/carcaça, cemitério.
