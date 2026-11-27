using UnityEngine;
using UnityEngine.InputSystem;

// Déplace le savon avec les flèches du clavier et le fait sauter avec Espace.
[RequireComponent(typeof(Rigidbody))]
public class SavonController : MonoBehaviour
{
    [SerializeField] float vitesse = 5f;        // mètres par seconde
    [SerializeField] float forceSaut = 5f;      // impulsion verticale
    [SerializeField] float distanceSol = 0.1f;  // marge pour détecter le sol

    Rigidbody rb;
    Collider col;
    Vector2 direction;
    bool sautDemande;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        // Le savon glisse sans basculer sur les côtés.
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    // Lecture du clavier à chaque image.
    void Update()
    {
        var clavier = Keyboard.current;
        if (clavier == null) return;

        float x = (clavier.rightArrowKey.isPressed ? 1f : 0f) - (clavier.leftArrowKey.isPressed ? 1f : 0f);
        float z = (clavier.upArrowKey.isPressed ? 1f : 0f) - (clavier.downArrowKey.isPressed ? 1f : 0f);
        direction = Vector2.ClampMagnitude(new Vector2(x, z), 1f);

        if (clavier.spaceKey.wasPressedThisFrame)
            sautDemande = true;
    }

    // Application du mouvement dans la boucle physique.
    void FixedUpdate()
    {
        Vector3 v = rb.linearVelocity;
        v.x = direction.x * vitesse;
        v.z = direction.y * vitesse;
        rb.linearVelocity = v;

        if (sautDemande && EstAuSol())
            rb.AddForce(Vector3.up * forceSaut, ForceMode.VelocityChange);
        sautDemande = false;
    }

    bool EstAuSol()
    {
        Vector3 bas = new Vector3(col.bounds.center.x, col.bounds.min.y + 0.01f, col.bounds.center.z);
        return Physics.Raycast(bas, Vector3.down, distanceSol + 0.01f, ~0, QueryTriggerInteraction.Ignore);
    }
}
