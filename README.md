# Antomancy

Simulação de ninho de formigas em Godot 4.3 (C#), visão de cima. O jogador só altera o ambiente; as formigas decidem sozinhas.

## Rodar
Abra a pasta no Godot 4.3 .NET, compile (Build) e rode `scenes/Main.tscn`.

## Configuração
Todos os números ficam em `SimConfig` (Resource). Crie `config/sim_config.tres` (Novo Resource > SimConfig) e edite no Inspector, incluindo as faixas ideais por entidade (ovo, larva, pupa, rainha, adulta). Valores padrão são neutros/zero: o design define os números.

## Estado
Esqueleto: mapa, difusão de índices, clima cíclico, feromônios com decaimento, aranha emboscadora, rainha, doença e escolha de ação por vontade. Ainda não implementado: execução das ações (movimento, forragear etc.), objetos colocados pelo jogador, eventos de inseto/carcaça.
