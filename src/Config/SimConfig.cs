using Godot;

namespace Antomancy.Config;

/// Todos os valores da simulação. Tudo zerado/neutro por padrão: o design define os números.
[Tool]
[GlobalClass]
public partial class SimConfig : Resource
{
    // Mapa
    [ExportGroup("Mapa")]
    [Export] public int Width = 128;
    [Export] public int Height = 96;
    [Export] public int Seed = 0;
    [Export] public int SurfaceRows = 40;   // linhas da superfície (topo); abaixo é subsolo
    [Export] public float PlantDensity = 0f;
    [Export] public float RockDensity = 0f;

    // Índices (por célula)
    [ExportGroup("Difusão de índices")]
    [Export] public float HumidityDiffusion = 0f;
    [Export] public float HeatDiffusion = 0f;
    [Export] public float HumidityEvaporation = 0f;
    [Export] public float HeatLoss = 0f;
    [Export] public float DirtGrowth = 0f;
    [Export] public float PlantHumidityHold = 0f;
    [Export] public float PlantHeatReduction = 0f;
    [Export] public float RockHumidityHold = 0f;
    [Export] public float RockHeatHold = 0f;
    [Export] public float PlantInsectAttraction = 0f;

    // Clima (ciclos aleatórios)
    [ExportGroup("Clima")]
    [Export] public Vector2 WeatherDurationRange = new(0, 0);
    [Export] public float RainHumidity = 0f;
    [Export] public float RainHeat = 0f;
    [Export] public float SunHumidity = 0f;
    [Export] public float SunHeat = 0f;
    [Export] public float WindHumidity = 0f;
    [Export] public float WindHeat = 0f;

    // Feromônios
    [ExportGroup("Feromônios")]
    [Export] public float PheromoneDecayTime = 0f;   // segundos; 0 = sem decaimento
    [Export] public float PheromoneDeposit = 0f;     // quantidade depositada por passagem

    // Doença/fungo
    [ExportGroup("Doença")]
    [Export] public float DiseaseChancePerIndex = 0f;
    [Export] public float DiseaseDrainPerSecond = 0f;

    // Aranha
    [ExportGroup("Aranha")]
    [Export] public float SpiderSpawnBaseChance = 0f;
    [Export] public float SpiderDensityRadius = 0f;
    [Export] public float SpiderAttackRadius = 0f;
    [Export] public float SpiderHungerPerSecond = 0f;
    [Export] public float SpiderHungryThreshold = 0f;

    // Rainha
    [ExportGroup("Rainha")]
    [Export] public float QueenEnergyPerEgg = 0f;
    [Export] public float QueenEnergyRegen = 0f;
    [Export] public float QueenMinComfortToLay = 0f;
    [Export] public float SoldierChancePerThreat = 0f;
    [Export] public float EggLayInterval = 0f;

    // Formigas
    [ExportGroup("Formigas")]
    [Export] public float AntMaxHealth = 1f;
    [Export] public float AntSpeed = 0f;
    [Export] public float ThreatPerDangerPheromone = 0f;

    /// Vontade base por [casta, ação]. Tamanho = Caste.Count * AntAction.Count (linha = casta).
    [ExportGroup("Vontade")]
    [Export] public float[] CasteActionBase = new float[2 * 8];
    /// Peso de cada índice de desconforto do ambiente sobre cada ação [índice(3), ação(8)].
    [Export] public float[] EnvDiscomfortWeight = new float[3 * 8];
    /// Peso de cada feromônio sobre cada ação [feromônio, ação]; feromônios: Perigo, Alimento, e 3x(Conforto, Desconforto).
    [Export] public float[] PheromoneWeight = new float[Sim.PheromoneKind.Count * 8];


    // Ações (regras definidas pelo design; números marcados "design" vieram do usuário)
    [ExportGroup("Ações")]
    [Export] public float AntMaxEnergy = 100f;           // design
    [Export] public float FoodUnitEnergy = 25f;          // design: 1 unidade de comida
    [Export] public float DigEnergyCost = 5f;            // design: cavar 1 tile
    [Export] public float AntEnergyDrainPerSecond = 0f;
    [Export] public float AntEatThreshold = 0f;          // come 1 unidade do estoque abaixo disso
    [Export] public float StarveDamagePerSecond = 0f;
    [Export] public int CarcassFoodUnits = 10;           // design: barata morta ~10 unidades
    [Export] public float FoodScentEmitPerUnit = 0f;
    [Export] public float FoodScentDiffusion = 0f;
    [Export] public float FoodScentDecay = 0f;
    [Export] public float WasteVanishSeconds = 600f;     // design: 10 minutos
    [Export] public float AntsPerRoomCell = 0f;          // capacidade para necessidade de câmaras
    [Export] public float WorkerDamage = 1f;             // design
    [Export] public float SoldierDamage = 5f;            // design
    [Export] public float AttackInterval = 3f;           // design (operária); assumido igual p/ soldado
    [Export] public float SpiderMaxHealth = 100f;        // design
    [Export] public float FightSenseRadius = 0f;
    [Export] public float[] HungerWeight = new float[8]; // peso de (1 - energia/máx) sobre cada ação
    [Export] public float InsectDeathInterval = 0f;      // evento: a cada N s morre um inseto na superfície e vira carcaça (0 = desligado)
    [Export] public int InitialWorkers = 0;
    [Export] public int InitialSoldiers = 0;

    [ExportGroup("Crescimento da cria")]
    [Export] public float EggDuration = 0f;
    [Export] public float LarvaGrowthNeeded = 0f;
    [Export] public float PupaDuration = 0f;
    [Export] public float LarvaHungerPerSecond = 0f;
    [Export] public float LarvaRegressPerSecond = 0f;
    [Export] public float GrowthDiscomfortPenalty = 0f;  // calor/umidade fora do ideal reduzem a velocidade
    [Export] public float QueenMaxEnergy = 100f;

    [ExportGroup("Estoque de comida")]
    [Export] public float StorageCellCapacity = 5f;       // design
    [Export] public float FoodPerAnt = 0.5f;              // design: 1 comida estocada para cada 2 formigas
    [Export] public float FoodShelfLifeIdeal = 3600f;     // design: 1h em condição ideal
    [Export] public float FoodShelfLifeWorst = 300f;      // design: 5 min no pior cenário
    [Export] public float SpoilWorstDiscomfort = 0f;      // desconforto (soma) que equivale ao pior cenário
    [Export] public float DirtPerSpoiledUnit = 1f;        // assumido 1:1 (design só disse "vira sujeira")
    [Export] public EntityComfort StorageComfort = new(); // faixas ideais para guardar comida

    [ExportGroup("Cemitério")]
    [Export] public int GraveCellCapacity = 1;             // sugestão do design (1?), configurável
    [Export] public float GraveMinDistanceFromNest = 0f;   // células a partir da entrada do ninho; não pode ser muito perto
    [Export] public float CorpseVanishSeconds = 0f;        // 0 = nunca some; design: somem com o tempo
    [Export] public float CorpseDirtPerSecond = 0f;        // sujeira por cadáver fora do cemitério
    [Export] public float GraveDirtPerBodyPerSecond = 0f;  // sujeira por corpo no cemitério (lotação aumenta)

    [ExportGroup("Fome da rainha")]
    [Export] public float QueenHungerThreshold = 50f;     // design: emite abaixo disso, mais forte quanto menor a energia
    [Export] public float ForageFrustrationBoost = 0f;    // quanto a frustração soma à vontade de forragear
    [Export] public float FrustrationGainPerSecond = 0f;
    [Export] public float FrustrationDecayPerSecond = 0f;

    // Ideais por entidade
    [ExportGroup("Faixas ideais")]
    [Export] public EntityComfort EggComfort = new();
    [Export] public EntityComfort LarvaComfort = new();
    [Export] public EntityComfort PupaComfort = new();
    [Export] public EntityComfort QueenComfort = new();
    [Export] public EntityComfort AdultComfort = new();
}
