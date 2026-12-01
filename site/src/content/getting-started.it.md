> Talk2Tia modifica progetti di engineering reali: verifica ogni modifica prima di salvare o scaricare, e segnala problemi
> e idee su [GitHub](https://github.com/insideapp-srl/talk2tia/issues).

Talk2Tia è un server MCP che permette a un assistente AI (Claude Code, Claude Desktop o qualunque client MCP)
di lavorare dentro Siemens TIA Portal V21 tramite l'API ufficiale Openness.

## Requisiti

- Windows 10/11 x64
- TIA Portal V21 con l'opzione **TIA Portal Openness** installata
- L'utente Windows deve far parte del gruppo locale **Siemens TIA Openness**
  (dopo l'aggiunta serve un logout e un nuovo login). Per aggiungere un utente al gruppo servono i **diritti di
  amministratore**: su un PC aziendale chiedi al reparto IT. Vedi [Gruppo utenti Openness](#gruppo-utenti-openness).
- .NET Framework 4.8 (incluso in Windows 10/11)

Lancia `talk2tia --doctor` per verificare l'ambiente.

### Gruppo utenti Openness

TIA Portal accetta connessioni Openness solo dai membri del gruppo locale **Siemens TIA Openness**, creato
dall'installazione di TIA Portal. Solo un amministratore può aggiungere utenti al gruppo. Da un PowerShell o un Prompt
dei comandi aperto con *Esegui come amministratore*:

```powershell
net localgroup "Siemens TIA Openness" "DOMINIO\utente" /add
```

Sostituisci `DOMINIO\utente` con l'account che usa TIA Portal (lo stampa il comando `whoami`). In alternativa usa
*Gestione computer* → *Utenti e gruppi locali* → *Gruppi* → *Siemens TIA Openness* → *Aggiungi*. Sui PC in dominio
l'appartenenza ai gruppi può essere gestita da Criteri di gruppo: in quel caso deve aggiungerla il reparto IT. La
modifica vale dopo un logout e un nuovo login (o un riavvio).

## Compilare dai sorgenti

```powershell
dotnet build -c Release
dotnet test
```

Gli assembly Siemens vengono referenziati dall'installazione di TIA Portal
(`C:\Program Files\Siemens\Automation\Portal V21\PublicAPI\V21\net48`) e non vengono mai copiati né inclusi nel repository.
Puoi cambiare il percorso con `dotnet build /p:TiaPublicApiDir=...` oppure, a runtime, con `TALK2TIA_PUBLICAPI_DIR`.

L'eseguibile si trova in `src\Talk2Tia.Server\bin\<Configuration>\net48\talk2tia.exe`.

## Installazione

Scarica `Talk2Tia-<versione>-x64.msi` dal [sito](https://talk2tia.insideapp.it) o dalle
[release](https://github.com/insideapp-srl/talk2tia/releases), oppure usa winget:

```powershell
winget install InsideApp.Talk2Tia            # aggiungi --scope machine per tutti gli utenti
```

Il setup chiede chi può usare Talk2Tia:

- **Solo per me** (consigliato): installa in `%LOCALAPPDATA%\Programs\Talk2Tia`, senza diritti di amministratore, e
  gli aggiornamenti si installano da soli.
- **Tutti gli utenti**: installa in `C:\Program Files\Talk2Tia`; installazione e aggiornamenti richiedono i diritti di
  amministratore. Le installazioni silenziose (`msiexec /i Talk2Tia-<versione>-x64.msi /qn`) usano questa modalità;
  aggiungi `ALLUSERS=2 MSIINSTALLPERUSER=1` per installare solo per l'utente.

In entrambi i casi `talk2tia` viene aggiunto al PATH. Riavvia il client MCP dopo l'installazione perché veda il nuovo PATH.

### Icona nell'area di notifica e aggiornamenti

Durante una sessione Talk2Tia mostra la sua icona nell'area di notifica di Windows: il menu indica la versione e le
sessioni attive e apre documentazione, sito, GitHub, InsideApp e la pagina per le donazioni. Una volta al giorno
Talk2Tia cerca una nuova release; la scarica, verifica il checksum SHA-256 e la firma InsideApp e ti avvisa. Scegli
**Installa l'aggiornamento**: viene installato quando tutte le sessioni Talk2Tia sono chiuse (chiudi e riapri il client
MCP). Anche `portal_status` segnala l'aggiornamento disponibile, così l'assistente può dirtelo. Si disattivano con
`"trayIcon": false` e `"updates": "off"` nella configurazione, oppure con `TALK2TIA_TRAY=0` e `TALK2TIA_UPDATES=off`.

## Configurare un client MCP

### Claude Code

```powershell
claude mcp add talk2tia -- talk2tia
```

### Claude Desktop

**Con un clic:** scarica `talk2tia-<versione>.mcpb` dall'[ultima release](https://github.com/insideapp-srl/talk2tia/releases/latest)
e aprilo con un doppio clic (oppure *Impostazioni > Estensioni > Installa estensione*). L'estensione contiene Talk2Tia,
quindi l'MSI non serve; nelle impostazioni trovi la modalità sola lettura e i gruppi di tool. Nell'estensione il
controllo aggiornamenti di Talk2Tia è disattivato: per aggiornare installa il `.mcpb` della nuova release. Talk2Tia è
anche nel [MCP Registry](https://registry.modelcontextprotocol.io) come `io.github.insideapp-srl/talk2tia`.

**Configurazione manuale** (`claude_desktop_config.json`, con l'MSI installato):

```json
{
  "mcpServers": {
    "talk2tia": {
      "command": "talk2tia",
      "env": { "TALK2TIA_TOOLSETS": "all" }
    }
  }
}
```

## Configurazione

Talk2Tia funziona senza configurazione. Un file JSON facoltativo decide quali tool riceve l'assistente e quali PLC può
leggere in runtime. Talk2Tia lo cerca in quest'ordine:

1. `--config <percorso>` sulla riga di comando;
2. la variabile d'ambiente `TALK2TIA_CONFIG`;
3. `%APPDATA%\Talk2Tia\config.json`, se esiste.

```jsonc
{
  // "full" (default) oppure "readonly"
  "profile": "readonly",
  // Facoltativo: gruppi di tool da esporre (default: tutti). "portal" è sempre incluso.
  "toolsets": ["plc", "online", "diagnostics"],
  // Facoltativo: tool aggiunti a profilo e gruppi. * è un carattere jolly.
  "allow": ["plc_compile"],
  // Facoltativo: tool tolti in ogni caso. Deny vince sempre.
  "deny": ["obj_*"],
  // Facoltativo: cartella dei file temporanei scambiati con TIA Portal (vedi sotto).
  "workDirectory": "%USERPROFILE%\\Talk2Tia\\work",
  // Facoltativo: icona nell'area di notifica (default true) e controllo aggiornamenti ("notify" di default, oppure "off").
  "trayIcon": true,
  "updates": "notify",
  // Facoltativo: PLC raggiungibili tramite la Web API della CPU, per i tool di diagnostica.
  "plcs": {
    "Linea1": {
      "address": "192.168.0.10",
      "username": "talk2tia",
      "passwordEnv": "TALK2TIA_LINEA1_PASSWORD",
      "certificateThumbprint": "3F2A...C9"
    }
  }
}
```

I tool vengono scelti in quest'ordine: `toolsets`, poi `profile`, poi `allow`, infine `deny`. I tool esclusi non vengono
proprio registrati, quindi l'assistente non li vede. Un nome sconosciuto in `allow` o `deny` blocca l'avvio con un errore,
così gli errori di battitura emergono subito. Con `talk2tia --doctor --config <percorso>` controlli il file: mostra il
profilo, quanti tool sono esposti e se ogni PLC risponde.

### Profilo sola lettura

`"profile": "readonly"` (oppure `--read-only`, oppure `TALK2TIA_READONLY=1`) espone solo i tool che leggono: blocchi, tag,
tipi, hardware, librerie, riferimenti incrociati, confronto online e diagnostica. Mantiene quello che serve per lavorare
senza modificare nulla: collegarsi a TIA Portal o avviarlo, aprire, selezionare e chiudere progetti, aprire librerie globali, configurare la
connessione online, andare online e offline, fare snapshot delle DB. Restano esclusi scrittura di codice, tag e hardware,
salvataggio, compilazione, modifiche alle librerie, download, `obj_set`/`obj_invoke`/`obj_create` e le azioni in runtime.
Puoi riaggiungere singoli tool con `allow`, per esempio `"allow": ["plc_compile"]`.

Per dare permessi diversi a client diversi, indica a ciascuno il proprio file con `TALK2TIA_CONFIG` nella sua
configurazione MCP.

### Web API del PLC (diagnostica)

I tool `diagnostics` leggono la CPU in funzione tramite la sua Web API: modo operativo, buffer di diagnostica, allarmi,
valori delle variabili e tabelle di controllo. CPU supportate: S7-1500 e CPU ET 200SP, S7-1200 G2 e PLCSIM Advanced con
web server. Buffer di diagnostica e allarmi richiedono firmware S7-1500 V3.0 o successivo; `diag_webapi_methods` mostra
cosa supporta una CPU.

Sulla CPU, in TIA Portal (*Proprietà > Web server*), poi carica la configurazione hardware:

1. attiva il web server sull'interfaccia usata dal PC;
2. in *Gestione utenti* aggiungi un utente per Talk2Tia con i diritti necessari: *lettura valori* e *lettura diagnostica*
   per il gruppo `diagnostics`; *scrittura valori*, *cambio modo operativo* e *tacitazione allarmi* solo se abiliti anche
   `diagnostics_write`;
3. rendi accessibili le variabili: *Accessibile da HMI/OPC UA/Web API* nelle DB e nelle tabelle delle variabili.

Nel file di configurazione, `passwordEnv` è il nome della variabile d'ambiente che contiene la password: la password non va
mai nel file. Impostala nella configurazione del client MCP (`env`) o nelle variabili d'ambiente dell'utente Windows.

Di default la CPU usa un certificato autofirmato. Rendilo affidabile con `certificateThumbprint` (SHA-1 o SHA-256, dal
certificato mostrato dal browser), oppure installa il certificato della CPU nell'archivio certificati di Windows.
`"allowUntrustedCertificate": true` salta il controllo ed è pensato solo per reti di test isolate. `timeoutSeconds` imposta
il timeout delle richieste (default 10).

Il gruppo `diagnostics_write` (`diag_write_variables`, `diag_set_operating_mode`, `diag_acknowledge_alarm`,
`diag_webapi_call`) agisce sull'impianto in funzione. Non fa mai parte del profilo sola lettura e ogni chiamata richiede
`confirm=true`. Per escluderlo del tutto, elenca in `toolsets` i gruppi che vuoi senza `diagnostics_write`.

`diag_db_snapshot` non usa la Web API: legge i valori attuali di una DB tramite TIA Portal mentre il PLC è raggiungibile
online, come *Snapshot dei valori attuali* nell'editor della DB.

## Variabili d'ambiente

| Variabile | Default | Scopo |
|---|---|---|
| `TALK2TIA_CONFIG` | — | Percorso del file di configurazione. |
| `TALK2TIA_TOOLSETS` | `all` | Gruppi di tool da esporre, separati da virgola: `portal,hardware,plc,online,diagnostics,diagnostics_write,library,hmi,object`. Sostituisce `toolsets` del file. Meno tool = meno contesto per il modello. |
| `TALK2TIA_READONLY` | `0` | `1` forza il profilo sola lettura. |
| `TALK2TIA_TRAY` | `1` | `0` nasconde l'icona nell'area di notifica. Sostituisce `trayIcon`. |
| `TALK2TIA_UPDATES` | `notify` | `off` disattiva il controllo degli aggiornamenti. Sostituisce `updates`. |
| `TALK2TIA_WORKDIR` | vedi sotto | Cartella dei file temporanei di esportazione/importazione scambiati con TIA Portal. Sostituisce `workDirectory` del file. |
| `TALK2TIA_PUBLICAPI_DIR` | dal registro | Cartella con `Siemens.Engineering.*.dll` (V21, net48). |

TIA Portal legge e scrive i file esportati nella cartella di lavoro, che quindi deve essere una cartella reale per
entrambi i processi. Il default è `%LOCALAPPDATA%\Talk2Tia\work`. Quando il client MCP è un'app MSIX (per esempio
l'app desktop di Claude installata dal Microsoft Store), Windows reindirizza AppData su una copia privata che TIA Portal
non vede: in quel caso Talk2Tia usa `%USERPROFILE%\Talk2Tia\work`. `talk2tia --doctor` mostra la cartella in uso.

## Prima sessione

1. Apri TIA Portal e il tuo progetto (oppure lascia che l'assistente ne avvii uno con `portal_start`).
2. Chiedi all'assistente di collegarsi: chiamerà `portal_attach`. TIA Portal mostra il popup di accesso Openness: confermalo.
3. Lavora in linguaggio naturale, per esempio:
   - "Elenca i blocchi di PLC_1 non consistenti e compila il software."
   - "Leggi FB_Conveyor in SCL, aggiungi un timer di rilevamento inceppamento e riscrivilo."
   - "Modifica questa rete di OB1 (KOP) per usare il nuovo FB motore."
   - "Crea un tipo di libreria da FB_Motor, rilascia la versione 1.0.0 e aggiorna tutti i PLC."
4. Le modifiche sono subito visibili nel progetto aperto ma **non vengono salvate** finché non chiami `project_save` (o salvi da TIA Portal).

## Come funziona la modifica del codice

| Linguaggio | Lettura | Scrittura |
|---|---|---|
| SCL / STL / DB / UDT | `plc_read_block` / `plc_read_type` con formato `scl` | `plc_write_scl` (sorgente testuale, tramite una sorgente esterna temporanea) |
| KOP / FUP (LAD / FBD) | `plc_read_block` con formato `document` (SIMATIC SD `.s7dcl` + `.s7res`) | `plc_write_document` |
| Qualunque linguaggio | formato `xml` (SimaticML) | `plc_write_xml` |

Dopo ogni scrittura lancia sempre `plc_compile`: il tool restituisce errori e warning con la loro posizione.

## Controllare le modifiche

Ogni tool di scrittura (`plc_write_scl`, `plc_write_document`, `plc_write_xml`, `plc_write_type`) esporta il blocco prima e
dopo la modifica e restituisce un `diff` in Markdown, così l'assistente può mostrare esattamente cosa è cambiato in TIA
Portal:

- **SCL, DB, UDT**: diff unificato del sorgente (righe `+` aggiunte, `-` tolte, tre righe di contesto);
- **KOP e FUP**: solo le reti cambiate, disegnate prima e dopo, con l'elenco degli elementi aggiunti e tolti, segnati anche
  nel disegno. Le reti SCL dentro un blocco KOP e le modifiche all'interfaccia sono mostrate come diff.

```text
┃                #MachineValve.Command    #MachineValve.Command
┃ + #DemoEnable        .LifeBit               .CommandRest
┠──────┤ ├────────────────┤/├───────────┬──────────(R)──────────
┃                                       │ #MachineValve.Command
┃                                       │     .CommandWork
┃                                       └──────────(R)──────────
```

`plc_diff_block` mostra la diff di una modifica proposta senza scriverla, per controllarla prima di applicarla.
`plc_render_block` disegna su richiesta le reti di qualunque blocco KOP/FUP. Con `showDiff=false` un tool di scrittura non
calcola la diff.

### La skill talk2tia

Il repository include una [Agent Skill](https://github.com/insideapp-srl/talk2tia/tree/main/plugins/talk2tia/skills/talk2tia) con le
indicazioni per l'assistente. Gli insegna a mostrare sempre queste diff, a lasciare intatti i disegni, a spiegarli e a
proporre un controllo prima delle modifiche grandi, e a segnalare problemi e idee agli sviluppatori (vedi sotto).
È allegata anche a ogni release come `talk2tia-skill.zip`.

- **Claude Code** (consigliato): installa il plugin Talk2Tia dal marketplace del repository. Aggiunge la skill e registra
  il server MCP installato dall'MSI (`talk2tia`, dal PATH); se hai già aggiunto a mano il server con lo
  stesso percorso, Claude Code mantiene la tua configurazione.
  ```text
  /plugin marketplace add insideapp-srl/talk2tia
  /plugin install talk2tia@talk2tia
  ```
  Si aggiorna con `/plugin update talk2tia@talk2tia` (oppure attiva l'aggiornamento automatico del marketplace in `/plugin`).
- **Claude Code, solo skill**: copia la cartella `talk2tia` dello zip in `%USERPROFILE%\.claude\skills\` (tutti i
  progetti) oppure in `.claude\skills\` dentro un progetto.
- **Claude Desktop / claude.ai**: carica `talk2tia-skill.zip` in *Impostazioni > Funzionalità > Skill*.

I disegni sono testo semplice, quindi si vedono uguali in tutti i client, terminale compreso. Il report HTML è facoltativo
e viene creato solo su richiesta.

### Segnalare problemi e idee

Quando un tool di Talk2Tia fallisce, richiede un workaround o manca una funzione che ti serve, l'assistente propone (una
volta sola) di segnalarlo. Prepara la segnalazione con `portal_feedback_report`, senza contenuti del progetto se non li
approvi, e scegli tu come inviarla: come [issue su GitHub](https://github.com/insideapp-srl/talk2tia/issues) o per e-mail
a [support@insideapp.help](mailto:support@insideapp.help). Nulla viene inviato senza la tua approvazione.

La guida è nella skill `talk2tia` ([argomento feedback](https://github.com/insideapp-srl/talk2tia/blob/main/plugins/talk2tia/skills/talk2tia/feedback.md)).
Puoi anche chiederlo direttamente: *"segnala questo problema agli sviluppatori di Talk2Tia"*.

## Sicurezza

- I tool distruttivi richiedono `confirm=true` (o `overwrite=true` per sostituire codice). L'assistente è istruito a chiedere prima.
- `plc_download` agisce sull'impianto reale: richiede un'approvazione esplicita, non ferma mai la CPU se non con `allowStop=true`
  e non reinizializza mai i blocchi dati se non con `reinitializeDataBlocks=true`.
- Ogni chiamata Openness gira su un unico thread STA dedicato, come richiesto dall'API.

## Limiti noti

- Le finestre di download che richiedono una password (CPU protette) vengono segnalate ma non compilate.
- Le schermate WinCC Unified non hanno ancora un tool di export dedicato: usa i tool `obj_*`.
- Le protezioni aziendali degli endpoint (ad esempio le regole ASR "prevalence" di Defender) possono bloccare un
  `talk2tia.exe` appena compilato e non firmato. Le release vanno firmate; in sviluppo chiedi all'IT un'esclusione per la cartella.

## Esclusione di responsabilità

Talk2Tia è fornito "così com'è", senza garanzie di alcun tipo. InsideApp S.r.l. non risponde di danni, perdite di dati,
fermi produttivi, lesioni o altre conseguenze derivanti dal suo utilizzo, comprese le modifiche apportate da assistenti
AI a progetti, programmi PLC o impianti. Ogni modifica deve essere verificata, collaudata e approvata da personale
qualificato prima di arrivare su una macchina reale. I termini completi sono nella licenza e nelle note legali del sito;
il setup MSI chiede di accettarli prima dell'installazione.
