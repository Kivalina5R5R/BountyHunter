namespace BountyHunter.Thieves
{
    // Every line the commander says over the radio, named after its code in
    // Voice_Guide_BH_Commander.md (A01 is A-01). Each has a Thai and an English recording in
    // Assets/Audio/Commander (BH_Commander_Thai_<code>.wav, BH_Commander_Eng_<code>.wav).
    public enum CommanderLine
    {
        // The intro and the rule cards before each part.
        A01, A02, A03,
        B01, B02, B03, B04, B05,

        // While a stage plays.
        G01, G02, G03,
        M01, M02,
        P01,
        W01, W02, W03,

        // The mini games and the boss.
        C01, C02, C03,
        D01,
        L01,
        V01, V02,
        X01, X02, X03, X04, X05,

        // The result.
        R01, R02, R03,
    }

    public static class CommanderLineCode
    {
        // "A-01" for A01, as the voice guide and the file names write it.
        public static string Code(this CommanderLine line)
        {
            string name = line.ToString();
            return name.Substring(0, 1) + "-" + name.Substring(1);
        }
    }
}
