using UnityEngine;

public class playerMana : MonoBehaviour
{
    //mana stats
    public float maxMana = 100.0f;
    public float currentMana;
    public float manaRegenPerSecond;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        currentMana = maxMana;
    }

    // Update is called once per frame
    void Update() //mana regen
    {
        if (currentMana < maxMana)
        {
            currentMana += manaRegenPerSecond * Time.deltaTime;
            currentMana = Mathf.Min(currentMana, maxMana); //if currentMana is > than maxMana set to maxMana
        }
    }

    public bool SpendMana(float amount) //subtracts mana for cost of cast
    {
        if (currentMana < amount)
        {
            return false;
        }
        else
        {
            currentMana -= amount;
            return true;
        }
    }
}
