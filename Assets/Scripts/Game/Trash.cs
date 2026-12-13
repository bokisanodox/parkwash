using UnityEngine;

// komad smeca na podu. kad ga pogodi mlaz odleti, vrti se, odskoci i nestane.
// iz kamiona moze doletjeti (Fling): odskoci, smiri se i ostane lezati
public class Trash : MonoBehaviour
{
    public Transform blob;     // mekana sjena ispod (skrivena dok leti)

    Vector3 vel, spinAxis, baseScale;
    Transform suckTo;
    float spin, dieAt = -1;
    bool flying;

    public bool Gone => dieAt > 0;

    // dok lezi, Update se ni ne poziva (stotine komada smeca = nula posla)
    public void Init()
    {
        baseScale = transform.localScale;
        enabled = false;
    }

    public void Blast(Vector3 dir)
    {
        if (Gone) return;
        vel = dir * Random.Range(6f, 10f) + Vector3.up * Random.Range(2.5f, 4.5f);
        spinAxis = Random.onUnitSphere;
        spin = Random.Range(400f, 900f);
        dieAt = Time.time + 1.1f;
        flying = false;
        if (blob != null) blob.gameObject.SetActive(false);
        enabled = true;
    }

    // robot ga usisa: klizne u robota i nestane
    public void Suck(Transform into)
    {
        if (Gone) return;
        suckTo = into;
        dieAt = Time.time + 0.35f;
        flying = false;
        enabled = true;
    }

    // leti, sleti, ostane
    public void Fling(Vector3 velocity)
    {
        if (Gone) return;
        vel = velocity;
        spinAxis = Random.onUnitSphere;
        spin = Random.Range(300f, 700f);
        flying = true;
        if (blob != null) blob.gameObject.SetActive(false);
        enabled = true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (suckTo != null)
        {
            transform.position = Vector3.Lerp(transform.position, suckTo.position, dt * 12f);
            transform.Rotate(Vector3.up, 600f * dt, Space.World);
            transform.localScale = baseScale * Mathf.Max(0f, (dieAt - Time.time) / 0.35f);
            if (Time.time > dieAt) Destroy(gameObject);
            return;
        }

        vel += Vector3.down * 9.81f * dt;
        var p = transform.position + vel * dt;
        if (p.y < 0)
        {
            p.y = 0;
            vel.y = -vel.y * 0.35f;
            vel.x *= 0.6f;
            vel.z *= 0.6f;
            spin *= 0.6f;
        }
        p.x = Mathf.Clamp(p.x, -ParkingWorld.Lot.x / 2, ParkingWorld.Lot.x / 2);
        p.z = Mathf.Clamp(p.z, -ParkingWorld.Lot.y / 2, ParkingWorld.StoreFront - 1f);
        transform.position = p;
        transform.Rotate(spinAxis, spin * dt, Space.World);

        if (flying)
        {
            // smirio se na tlu: uspravi se, vrati sjenu, prestani raditi
            if (p.y <= 0.001f && vel.sqrMagnitude < 0.6f)
            {
                flying = false;
                transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                if (blob != null)
                {
                    blob.gameObject.SetActive(true);
                    blob.SetPositionAndRotation(new Vector3(p.x, 0.008f, p.z), Quaternion.Euler(90, 0, 0));
                }
                enabled = false;
            }
            return;
        }

        float left = dieAt - Time.time;
        if (left < 0.25f) transform.localScale = baseScale * Mathf.Max(0f, left / 0.25f);
        if (left <= 0) Destroy(gameObject);
    }
}
