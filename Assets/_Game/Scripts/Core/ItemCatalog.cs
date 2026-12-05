namespace SantaHeist
{
    /// Identyfikatory przedmiotów i ich polskie nazwy do HUD-u.
    public static class ItemCatalog
    {
        public static readonly string[] Ids =
        {
            "GameConsole", "TeddyBear", "Phone", "Laptop", "Watch",
            "Perfume", "Sneakers", "Tablet", "Jewelry", "Headphones"
        };

        public static string NameOf(string id)
        {
            switch (id)
            {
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
                default: return id;
            }
        }
    }
}
