using TMPro;
using UnityEngine;

/// <summary>Wallet balance and the reward available from the BEC's current charge.</summary>
public class EctoplasmMonitor : MonoBehaviour
{
    [SerializeField] private BigEtherCollider colliderLogic;
    [SerializeField] private EctoplasmWallet wallet;
    [SerializeField] private TMP_Text totalEctoplasmText;
    [SerializeField] private TMP_Text currentEctoplasmText;

    private double _previousBalance;
    private bool _hasBalance;

    private void OnEnable()
    {
        _hasBalance = false;
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        double balance = wallet != null ? wallet.Balance : 0d;
        Display(totalEctoplasmText, balance);
        Display(currentEctoplasmText, colliderLogic != null ? colliderLogic.CalculateReward() : 0d);

        if (_hasBalance && balance != _previousBalance && totalEctoplasmText != null &&
            totalEctoplasmText.TryGetComponent(out EctoplasmText feedback))
        {
            if (balance > _previousBalance) feedback.GoodAnimation();
            else feedback.SpendAnimation();
        }
        _previousBalance = balance;
        _hasBalance = true;
    }

    private static void Display(TMP_Text label, double value)
    {
        if (label == null) return;
        if (label.TryGetComponent(out EctoplasmText display)) display.SetValue(value);
        else
        {
            string formatted = EctoplasmNumberFormatter.Compact(value);
            if (label.text != formatted) label.text = formatted;
        }
    }
}
