namespace TheSecret.Models.Configuration;
public sealed class BankTransferSettings
{
    public bool Enabled { get; set; } = true;
    public string BankName { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string BranchName { get; set; } = "";
    public string Instructions { get; set; } = "Include the payment reference with your transfer, then submit your receipt for verification.";
}
