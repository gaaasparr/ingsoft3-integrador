# Configuración de Azure + GitHub para el pipeline

Orden recomendado para la **primera** corrida:

1. Crear los recursos de Azure → `infra/crear-recursos-azure.ps1`
2. Cargar secrets y environments en GitHub (este archivo, pasos A y B)
3. Subir el código por una rama + PR → corren `BuildDotnet` y `BuildAngular`
4. Proteger `main` exigiendo esos dos checks (paso C; solo aparecen después de que corrieron una vez)
5. Mergear el PR → pipeline completo → aprobar el deploy a PROD

> Antes del primer push: `referencia/trabajo-practico-08.md` tiene una connection string con contraseña real del TP. Borrala del archivo (o no subas `referencia/`).

---

## 0. Crear los recursos de Azure

Requiere Azure CLI con sesión iniciada:

```powershell
az login
```
```powershell
.\infra\crear-recursos-azure.ps1
```

Qué crea:

| Recurso | Nombre | SKU | Costo aprox. |
|---|---|---|---|
| Grupo de recursos | `GasparUCC-Integrador` | – | – |
| Container Registry | `gasparbibliotecaacr` | Basic | ~USD 5/mes |
| Plan App Service Linux (eastus2) | `LinuxAppPlan01` | B1 | ~USD 13/mes |
| App Service API QA / Front QA | `gr-biblioteca-api-qa` / `gr-biblioteca-front-qa` | (plan) | – |
| App Service API PROD / Front PROD | `gr-biblioteca-api-prod` / `gr-biblioteca-front-prod` | (plan) | – |
| SQL Server lógico | `gaspar-biblioteca-sql` | – | – |
| Base QA / Base PROD | `biblioteca-qa` / `biblioteca-prod` | Basic (5 DTU) | ~USD 5/mes c/u |
| Service principal | `gh-biblioteca-cicd` | Contributor sobre el grupo | – |

Total: unos **USD 28/mes** (~USD 0,93/día), descontados primero del crédito. La suscripción es de pago por uso: lo que exceda el crédito, o quede prendido después de que venza, **se cobra a la tarjeta**. Creá una alerta de presupuesto (Cost Management → Presupuestos) y borrá todo después de la defensa con:

```powershell
az group delete --name GasparUCC-Integrador --yes
```

El service principal no está dentro del grupo de recursos, así que se borra aparte:
```powershell
az ad sp delete --id (az ad sp list --display-name gh-biblioteca-cicd --query "[0].appId" -o tsv)
```

Si `brazilsouth` no está permitida en tu suscripción (Azure for Students limita regiones), cambiá `$location` en el script.

---

## A. Secrets del repositorio

GitHub → repo → **Settings → Secrets and variables → Actions → New repository secret**

| Nombre | Valor | Lo usa |
|---|---|---|
| `AZURE_CREDENTIALS` | JSON que imprime `az ad sp create-for-rbac --json-auth` (el script lo copia al portapapeles) | `azure/login` en DockerBuildAndPush, deploy QA y PROD |
| `CNN_STRING_QA` | connection string de la base `biblioteca-qa` | deploy QA |
| `MSSQL_SA_PASSWORD` | contraseña para el SQL Server descartable del job `IntegrationTestsLocal` (8+ caracteres con mayúsculas, minúsculas, números y un símbolo) | `IntegrationTestsLocal` (funciona **sin Azure**) |

`MSSQL_SA_PASSWORD` es el único secret que hace falta mientras no haya Azure. Para generar una contraseña válida y copiarla al portapapeles sin que quede en pantalla:

```powershell
Set-Clipboard ('Ci_' + [guid]::NewGuid().ToString('N').Substring(0, 16) + 'Aa1!')
```

### Variable que activa el deploy

Pestaña **Variables** (al lado de Secrets) → **New repository variable**:

| Nombre | Valor | Para qué |
|---|---|---|
| `AZURE_DEPLOY_ENABLED` | `true` | Sin esta variable, los pushes a `main` hacen build + tests unitarios + `IntegrationTestsLocal` (docker-compose) y saltean todo lo de Azure. Crearla **recién** cuando existan los recursos y los secrets. |

## B. Environments

GitHub → repo → **Settings → Environments → New environment**

### `qa`
- Sin reglas de protección. Solo sirve para ver en GitHub qué commit está desplegado en QA.

### `production`
- **Required reviewers:** agregate a vos mismo.
- **Prevent self-review: DESTILDADO.** Trabajo solo: si está tildado, nadie podría aprobar mis deploys.
- **Deployment branches and tags:** *Selected branches* → `main`. Así una rama cualquiera no puede desplegar a PROD.
- **Environment secrets → Add secret:**

| Nombre | Valor |
|---|---|
| `CNN_STRING_PROD` | connection string de la base `biblioteca-prod` |

> Por qué `CNN_STRING_PROD` va en el environment y no en el repo: GitHub solo se lo entrega a jobs de `production`, y recién **después** de la aprobación. Ningún otro job (ni un PR) puede leerlo.

## C. Proteger `main`

GitHub → repo → **Settings → Rules → Rulesets → New branch ruleset** (o *Branches → Add classic branch protection rule*):

- **Target:** `main` (Include default branch)
- **Enforcement:** Active
- **Bypass list:** vacía (ni siquiera el admin se saltea la regla)
- ✅ **Restrict deletions**
- ✅ **Block force pushes**
- ✅ **Require a pull request before merging**
  - **Required approvals: 0**. GitHub no deja aprobar tu propio PR; con 1 no podría mergear nunca. La aprobación humana está en el environment `production`.
- ✅ **Require status checks to pass**
  - Agregar `BuildDotnet` y `BuildAngular`. Aparecen en el buscador después de la primera corrida del workflow en un PR.
  - ✅ *Require branches to be up to date before merging*

Resultado: a `main` solo entra código que compila y pasa los tests unitarios, y solo por PR.

---

## Regenerar un secret perdido

- **Contraseña de SQL** (después actualizá `CNN_STRING_QA` y `CNN_STRING_PROD` con la nueva):
  ```powershell
  az sql server update -g GasparUCC-Integrador -n gaspar-biblioteca-sql --admin-password "<nueva>"
  ```
- **AZURE_CREDENTIALS:**
  ```powershell
  az ad sp create-for-rbac --name gh-biblioteca-cicd --role Contributor --scopes (az group show -n GasparUCC-Integrador --query id -o tsv) --json-auth
  ```

## Para conectarte a una base desde tu PC (opcional)

El firewall solo deja entrar a servicios de Azure. Para entrar con Azure Data Studio o SSMS, agregá tu IP:

```powershell
az sql server firewall-rule create -g GasparUCC-Integrador -s gaspar-biblioteca-sql -n MiPC --start-ip-address <tu-ip> --end-ip-address <tu-ip>
```
