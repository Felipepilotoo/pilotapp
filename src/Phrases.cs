namespace PilotApp
{
    /// <summary>Uma frase do spotter. Pode ter uma gravação própria (Documentos\PilotApp\vozes\{Key}.wav).</summary>
    public class Phrase
    {
        public readonly string Group, Key, Text;
        public Phrase(string group, string key, string text) { Group = group; Key = key; Text = text; }
    }

    /// <summary>Catálogo de todas as frases fixas que o app fala.</summary>
    public static class Phrases
    {
        // Spotter lado a lado
        public static readonly Phrase CarLeft = new Phrase("Lado a lado", "carro_esquerda", "Carro à esquerda");
        public static readonly Phrase CarRight = new Phrase("Lado a lado", "carro_direita", "Carro à direita");
        public static readonly Phrase ThreeWide = new Phrase("Lado a lado", "tres_lado_a_lado", "Três lado a lado, você no meio");
        public static readonly Phrase Clear = new Phrase("Lado a lado", "livre", "Livre");
        public static readonly Phrase ClearLeft = new Phrase("Lado a lado", "livre_esquerda", "Livre à esquerda");
        public static readonly Phrase ClearRight = new Phrase("Lado a lado", "livre_direita", "Livre à direita");
        public static readonly Phrase StillThere = new Phrase("Lado a lado", "ainda_ai", "Ainda aí");
        public static readonly Phrase StillMiddle = new Phrase("Lado a lado", "ainda_no_meio", "Ainda no meio");

        // Carros mais rápidos
        public static readonly Phrase Faster = new Phrase("Carros mais rápidos", "rapido_chegando", "Carro mais rápido chegando");
        public static readonly Phrase FasterLeft = new Phrase("Carros mais rápidos", "rapido_esquerda", "Carro mais rápido chegando pela esquerda");
        public static readonly Phrase FasterRight = new Phrase("Carros mais rápidos", "rapido_direita", "Carro mais rápido chegando pela direita");

        // Bandeiras e box
        public static readonly Phrase Blue = new Phrase("Bandeiras e box", "bandeira_azul", "Bandeira azul");
        public static readonly Phrase FullYellow = new Phrase("Bandeiras e box", "amarela_geral", "Bandeira amarela geral, reduza");
        public static readonly Phrase Resume = new Phrase("Bandeiras e box", "pista_vai_abrir", "Prepare-se, a pista vai abrir");
        public static readonly Phrase Green = new Phrase("Bandeiras e box", "bandeira_verde", "Bandeira verde");
        public static readonly Phrase YellowHere = new Phrase("Bandeiras e box", "amarela_setor", "Amarela neste setor, cuidado");
        public static readonly Phrase YellowNext = new Phrase("Bandeiras e box", "amarela_proximo", "Amarela no próximo setor");
        public static readonly Phrase Limiter = new Phrase("Bandeiras e box", "limitador", "Limitador!");

        // Voltas e combustível
        public static readonly Phrase PersonalBest = new Phrase("Voltas e combustível", "recorde_pessoal", "Recorde pessoal!");
        public static readonly Phrase SessionBest = new Phrase("Voltas e combustível", "melhor_sessao", "Melhor volta da sessão");
        public static readonly Phrase InvalidLap = new Phrase("Voltas e combustível", "volta_invalida", "Volta inválida");
        public static readonly Phrase Fuel3 = new Phrase("Voltas e combustível", "combustivel_3", "Combustível para 3 voltas");
        public static readonly Phrase Fuel2 = new Phrase("Voltas e combustível", "combustivel_2", "Combustível para 2 voltas");
        public static readonly Phrase Fuel1 = new Phrase("Voltas e combustível", "combustivel_1", "Combustível para 1 volta");
        public static readonly Phrase FuelCritical = new Phrase("Voltas e combustível", "combustivel_critico", "Combustível crítico, entre nos boxes nesta volta");

        public static readonly Phrase[] All =
        {
            CarLeft, CarRight, ThreeWide, Clear, ClearLeft, ClearRight, StillThere, StillMiddle,
            Faster, FasterLeft, FasterRight,
            Blue, FullYellow, Resume, Green, YellowHere, YellowNext, Limiter,
            PersonalBest, SessionBest, InvalidLap, Fuel3, Fuel2, Fuel1, FuelCritical
        };

        public static Phrase Fuel(int laps)
        {
            return laps <= 1 ? Fuel1 : laps == 2 ? Fuel2 : Fuel3;
        }
    }
}
