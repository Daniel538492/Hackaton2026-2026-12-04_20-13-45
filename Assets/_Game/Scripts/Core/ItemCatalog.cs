namespace SantaHeist
{
    /// Identyfikatory wszystkich 32 prezentów (oryginalne + Wooden Toy Pack + własne prezenty 3D) i ich polskie nazwy.
    public static class ItemCatalog
    {
        public static readonly string[] Ids =
        {
            // Oryginalne (10)
            "GameConsole", "TeddyBear", "Phone", "Laptop", "Watch",
            "Perfume", "Sneakers", "Tablet", "Jewelry", "Headphones",

            // Nowe assety: Wooden Toy Pack (10)
            "WoodenDog", "FishingMagnets", "HammerTable", "BlockStack", "RattleBall",
            "RattleRings", "RingOfRings", "CircularStacker", "OctagonStacker", "SquareStacker",

            // Własne prezenty 3D (12)
            "Guitar", "Skateboard", "ToyRobot", "SoccerBall", "RetroCamera", "SnowGlobe",
            "BoardGame", "PiggyBank", "ToyTrain", "ToyDrone", "Telescope", "Crown"
        };

        public static string NameOf(string id)
        {
            switch (id)
            {
                // Oryginalne
                case "GameConsole": return "Konsola";
                case "TeddyBear": return "Miś";
                case "Phone": return "Telefon";
                case "Laptop": return "Laptop";
                case "Watch": return "Zegarek";
                case "Perfume": return "Perfumy";
                case "Sneakers": return "Buty";
                case "Tablet": return "Tablet";
                case "Jewelry": return "Biżuteria";
                case "Headphones": return "Słuchawki";

                // Wooden Toy Pack
                case "WoodenDog": return "Drewniany piesek";
                case "FishingMagnets": return "Gra wędkarska";
                case "HammerTable": return "Przebijanka";
                case "BlockStack": return "Drewniane klocki";
                case "RattleBall": return "Grzechotka kulka";
                case "RattleRings": return "Grzechotka kółka";
                case "RingOfRings": return "Kółko sensoryczne";
                case "CircularStacker": return "Piramidka okrągła";
                case "OctagonStacker": return "Piramidka kolorowa";
                case "SquareStacker": return "Wieża z klocków";

                // Własne prezenty 3D
                case "Guitar": return "Gitara";
                case "Skateboard": return "Deskorolka";
                case "ToyRobot": return "Robot zabawka";
                case "SoccerBall": return "Piłka nożna";
                case "RetroCamera": return "Aparat foto";
                case "SnowGlobe": return "Kula śnieżna";
                case "BoardGame": return "Gra planszowa";
                case "PiggyBank": return "Skarbonka";
                case "ToyTrain": return "Kolejka";
                case "ToyDrone": return "Dron";
                case "Telescope": return "Teleskop";
                case "Crown": return "Korona";
                case "BirchRod": return "Rózga";
                case "GiftBox": return "Prezent";

                default: return id;
            }
        }
    }
}
