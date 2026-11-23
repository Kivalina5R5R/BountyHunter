namespace BountyHunter.Thieves
{
    // One character's place in the final standings: who it is, the bounty they ended with, the
    // number of the player who played it and that player's name from the Fortal launcher ("" when
    // the launcher does not know them).
    public readonly struct ResultStanding
    {
        public ResultStanding(string character, int score, int player, string playerName)
        {
            Character = character;
            Score = score;
            Player = player;
            PlayerName = playerName ?? "";
        }

        public string Character { get; }
        public int Score { get; }
        public int Player { get; }
        public string PlayerName { get; }
    }
}
