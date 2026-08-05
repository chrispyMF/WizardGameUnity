
using UnityEngine;

public class castMagic : MonoBehaviour
{
    //mana
    public playerMana mana;
    //projectile 
    public GameObject spell;
    //projectile force
    public float upwardForce, projectileForce;
    //casting stats
    public float timeBetweenCast, spread, reloadTime, manaCost;
    public int spellsPerTap, spellsShot;
    public bool allowButtonHold;

    //bools
    bool casting, readyToCast, reloading;
    //Reference
    public Camera fpsCam;
    public Transform attackPoint;

    //bug fixing
    public bool allowInvoke = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        readyToCast = true;
    }

    // Update is called once per frame
    void Update()
    {
        MyInput();
    }
    private void MyInput()
    {
        //check if allowed to hold down button and take corresponding input 
        if (allowButtonHold) 
        {
            casting = Input.GetKey(KeyCode.Mouse0);
        }
        else
        {
            casting = Input.GetKeyDown(KeyCode.Mouse0);
        }

        //shooting
        if (readyToCast && casting && !reloading)
        {
            Debug.Log("trying to cast");
            if (mana.SpendMana(manaCost))
            {
                Debug.Log("Casting");
                Cast();
            }
            else
            {
                Debug.Log("no mana");
            }
        }
    }

    private void Cast()
    {
        readyToCast = false;

        //Find the exact hit position using raycast

        Ray ray = fpsCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0)); //ray through middle of screen
        RaycastHit hit;

        //check if ray hits something
        Vector3 targetPoint;
        if (Physics.Raycast(ray, out hit))
        {
            targetPoint = hit.point;
        }
        else
        {
            targetPoint = ray.GetPoint(75);
        }

        //Calculate direction from attackPoint to targetPoint
        Vector3 directionWithoutSpread = targetPoint - attackPoint.position;

        //calculate spread
        float x = Random.Range( -spread, spread);
        float y = Random.Range(-spread, spread);
        Vector3 directionWithSpread = directionWithoutSpread + new Vector3 (x, y, 0);

        //instantiate spell
        GameObject currentSpell = Instantiate(spell, attackPoint.position, Quaternion.identity); //stored spawned spell in this var
        //rotate spell to shoot direction
        currentSpell.transform.forward = directionWithSpread.normalized;

        //Add forces to bullet
        currentSpell.GetComponent<Rigidbody>().AddForce(directionWithSpread.normalized * projectileForce, ForceMode.Impulse);
        currentSpell.GetComponent<Rigidbody>().AddForce(fpsCam.transform.up * upwardForce, ForceMode.Impulse);

        //Invoke resetSpell function
        if (allowInvoke)
        {
            Invoke("ResetShot", timeBetweenCast);
            allowInvoke = false;
        }
    }

        //if more than one spells per tap, repeats shoot fucntion
       //f (spellsShot < spellsPerTap)
      //{
      //    Shoot();
      //}

        private void ResetShot()
        {
            readyToCast = true;
             allowInvoke = true;
        }
    }
