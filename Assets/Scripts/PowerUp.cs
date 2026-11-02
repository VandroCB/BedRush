using UnityEngine;

// remaining: Super Lantern, Mask
public enum PowerUpType
{
    Battery,
    Heart,
    Lantern,
    SuperLantern,
    Mask,
    Shockwave
}

/*
Each powerup lying on the floor. Needs a Collider2D with "Is Trigger" ticked.
If the player can't use it (like heart at max lives), it stays on the floor. Can be pickd later.
 */

[RequireComponent(typeof(Collider2D))]
public class PowerUp : MonoBehaviour
{

    [SerializeField] private PowerUpType type;
    // In case a powerup is not pickable
    private void OnTriggerStay2D(Collider2D other)
    {
        GameObject player = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;

        if (!player.TryGetComponent(out PlayerHealth health))
            return;

        if (TryApply(player, health))
            Destroy(gameObject);
    }

    private bool TryApply(GameObject player, PlayerHealth health)
    {
        player.TryGetComponent(out Flashlight flashlight);
        player.TryGetComponent(out PlayerPowerUps powerUps);

        switch (type)
        {
            case PowerUpType.Heart:
                return health.TryHeal(GameConfig.HeartPickupLives);

            case PowerUpType.Battery:
                if (flashlight == null) return false;
                flashlight.AddBattery(GameConfig.BatteryPickupPercent);
                return true;

            case PowerUpType.Lantern:
                if (powerUps == null) return false;
                powerUps.ActivateLantern();
                return true;

            case PowerUpType.SuperLantern:
                if (powerUps == null) return false;
                powerUps.ActivateSuperLantern();
                return true;

            case PowerUpType.Mask:
                if (powerUps == null) return false;
                powerUps.ActivateMask();
                return true;

            case PowerUpType.Shockwave:
                // false if the player already holds one: it stays on the floor
                return powerUps != null && powerUps.TryPickShockwave();
        }

        return false;
    }
}
