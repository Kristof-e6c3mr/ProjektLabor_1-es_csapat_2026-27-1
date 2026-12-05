# ProjektLabor_1-es_csapat_2026-27-1
Ez a Pannon Egyetem 2026/27/1-es félév Projekt labor (VEMIINB336PL) 1-es csapatának Egyetemi Kulcs- és Teremnyilvántartó Rendszer feladata.

---

## Indítási Útmutató (Parancssorból)
A rendszer elindításához a gépeden telepítve kell legyen a **Docker** (és Windows/macOS esetén a **Docker Desktop**).

1. **Előfeltételek ellenőrzése:** Nyiss meg egy terminált a projekt gyökérmappájában (ahol a `docker-compose.yml` van), és győződj meg róla, hogy a Docker fut:
   - `docker --version`
   - `docker compose version`

2. **A rendszer buildelése és indítása:** Futtasd az alábbi parancsot a konténerek elindításához (háttérben `-d`-vel, vagy anélkül előtérben):
   - `docker compose up --build`
   *(Tiszta újraindításhoz előtte: `docker system prune -a --volumes -f`)*
   Ez felépíti a frontendet és a backendet a saját Dockerfile-jaik alapján, elindítja a PostgreSQL adatbázist, lefuttatja az EF Core migrációkat, és feltölti a kezdeti tesztadatokat.

3. **A rendszer leállítása:**
   - `docker compose down` *(kötetek törlésével: `docker compose down -v`)*

---

## Hálózati Portok és Szolgáltatások
A projekt a Docker Compose környezetben az alábbi portokon érhető el:
- **Frontend (`projectlab1`):** `http://localhost:5000` (konténeren belül: `8080`)
- **Backend (`webapi`):** `http://localhost:8080` — API és Scalar API Dokumentáció: `http://localhost:8080/scalar/v1`
- **Adatbázis (`db`):** `localhost:5432` (PostgreSQL, adatbázis: `BlazorAppDb`, felhasználó: `admin`)

---

## Főbb Funkciók és Szerepkörök
- **Oktató:** teremfoglalás (felszereltség-igénnyel és ütközésvizsgálattal), saját foglalások megtekintése/törlése, saját 6 jegyű PIN kód lekérdezése.
- **Portás:** oktató azonosítása PIN kód alapján, kulcsok és mesterkulcsok kiadása/visszavétele, hibajegyek rögzítése, **Virtuális Kulcsszekrény** (extra funkció: emeletenkénti és státusz szerinti nézet, kiadásnál és visszavételnél az érintett kulcs 1 perces kiemelésével).
- **Adminisztrátor:** termek, felszereltségek, kulcsok, mesterkulcs-jogosultságok, karbantartási idősávok és hibajegyek kezelése, virtuális kulcsszekrény megtekintése.
- **Üzemeltetési Igazgató:** statisztikák és riportok (KPI-k, napi és heti forgalmi kimutatások, teremkihasználtság, határidőn túli kulcsleadások figyelése, CSV export), valamint szűrhető Audit Log elemzés.
- **Háttérfolyamatok:** automatikus No-Show figyelés és határidőn túli kulcsleadások észlelése, minden művelet naplózásával.

---

## Rendszerséma és Architektúra
A rendszer egy többrétegű, konténerizált (Docker) webes alkalmazás, amely különválasztja a felhasználói felületet, az üzleti logikai backendet és az adatbázis-kezelést:
- **Blazor Frontend (`ProjectLab1`):** interaktív szerver oldali webes felület szerepkör-alapú menüvel és nézetekkel.
- **WebApi Backend (`.NET 10` / `EF Core`):** JWT + RBAC védett REST API végpontok, üzleti logika, háttérszolgáltatások, Scalar API dokumentáció (`/scalar/v1`).
- **PostgreSQL Adatbázis (`db`):** 3NF relációs adatmodell migrációkkal, indexekkel és megszorításokkal.

---

## Rendszerterv
<p align="center">
  <img src="images/rendszerterv.png" alt="Rendszerterv" width="450" />
</p>

---

## Osztálydiagram
<img src="images/osztalydiagram.png" alt="Osztálydiagram" width="700" />

---

## Tesztelési Fiókok (Seed Adatok)
A rendszer az első induláskor automatikusan feltölti a tesztfelhasználókat a `DbInitializer` segítségével.

| Szerepkör | Felhasználónév / E-mail cím | Jelszó |
| :--- | :--- | :--- |
| **Adminisztrátor** | `admin@uni.hu` | `titkos123` |
| **Üzemeltetési Igazgató** | `uzemeltetes@uni.hu` | `titkos123` |
| **Portás** | `portas@uni.hu` | `titkos123` |
| **Oktató** | `kiss.o@uni.hu` | `titkos123` |

> **Megjegyzés:** Ezek fejlesztői tesztadatok. A jelszavak a `SEED_PASSWORD` környezeti változóból töltődnek be (a `docker-compose.yml`-ben `titkos123`, ennek hiányában `Titkos123!`), és BCrypt hash-sel kerülnek tárolásra.
