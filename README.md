# FestivalBooking

Eksamensprojekt i System Integration.

Projektet undersøger, hvordan en reservationssaga håndterer billetreservation
og betaling, når betalingen gennemføres efter reservationens udløb.

Systemet omfatter ét arrangement med to billetter og én billet pr. reservation.


## Forløb

1. Kunden opretter en reservation gennem bookingservicens API.
2. Billetten reserveres i 30 sekunder.
3. Bookingservicen sender `PaymentRequested` gennem RabbitMQ.
4. Betalingsservicen simulerer betalingen og sender `PaymentSucceeded`.
5. Bookingservicen bekræfter en gyldig reservation.
6. Hvis reservationen er udløbet, sender bookingservicen `RefundRequested`.
7. Betalingsservicen registrerer tilbagebetalingen og sender `PaymentRefunded`.

Tilbagebetaling er sagaens kompenserende handling.

Gentagne betalingsanmodninger genbruger den eksisterende betaling.
Gentagne tilbagebetalingsanmodninger genkendes, så den simulerede
tilbagebetaling kun udføres én gang.

## Forudsætninger

- .NET 8 SDK
- Docker Desktop med Docker Compose
- Rider eller en anden .NET-editor

Kommandoerne nedenfor køres fra løsningens rodmappe.

## Start projektet

### 1. Start RabbitMQ

Start Docker Desktop, og kør:

```powershell
docker compose up -d
```

RabbitMQs administrationsside findes på:

http://localhost:15672

Lokale udviklingsoplysninger:

- Brugernavn: `festival`
- Adgangskode: `festival_dev_password`

### 2. Start PaymentService

Åbn en terminal i rodmappen, og kør:

```powershell
dotnet run --project .\PaymentService\PaymentService.csproj --no-launch-profile -- --urls http://localhost:5102 --environment Development
```

### 3. Start BookingService

Åbn en anden terminal i rodmappen, og kør:

```powershell
dotnet run --project .\BookingService\BookingService.csproj --no-launch-profile -- --urls http://localhost:5101 --environment Development
```

Swagger findes på:

http://localhost:5101/swagger

## Afprøvning gennem Swagger

### Betaling inden fristen

Sæt betalingsforsinkelsen til to sekunder i
`PaymentService/appsettings.Development.json`:

```json
"PaymentSimulation": {
  "DelaySeconds": 2
}
```

1. Åbn `POST /api/reservations`, og vælg **Try it out**.
2. Indsend følgende request:

```json
{
  "customerId": "11111111-1111-1111-1111-111111111111"
}
```

3. Kopier reservationens `id` fra response body.
4. Vent cirka tre sekunder.
5. Hent reservationen med id'et på `GET /api/reservations/{id}`.

Forventet resultat:

```json
{
  "status": "Confirmed",
  "paymentStatus": "Paid"
}
```

### Betaling efter fristen

Ret forsinkelsen til 40 sekunder. 

```json
"PaymentSimulation": {
  "DelaySeconds": 40
}
```


Genstart PaymentService, og opret en ny reservation.
- inden for 30 sekunder forventes `PendingPayment` og `Pending`.
- Efter cirka 30-39 sekunder forventes `Expired` og `Pending`.
- Efter cirka 40+ sekunder forventes `Expired` og `Refunded`.

Tilstanden `RefundPending` kan være kortvarig, fordi tilbagebetalingen
simuleres uden ekstra forsinkelse.

### Udsolgt

Med to bekræftede reservationer vil et nyt reservationsforsøg give
`409 Conflict`.

Genstart BookingService for at begynde en ny afprøvning med tomt
reservationslager. Vent først, til igangværende betalingsforløb er afsluttet.

## Automatiserede tests

Åbn løsningen i Rider, og kør alle tests i projektet `Tests`.

Testpakken indeholder 20 testcases, herunder:

- Bekræftelse og udløb før, præcis ved og efter reservationsfristen.
- Beskyttelse af allerede bekræftede reservationer.
- Tre samtidige reservationsforsøg til to billetter.
- Genreservation efter udløb.
- Forsinket betaling og tilbagebetaling.
- Gentagne betalingsanmodninger og betalings-/tilbagebetalingssvar.
- Afvisning af et forkert betalings-ID ved tilbagebetaling.

Testene undersøger logikken direkte og bruger en fake beskedafsender,
hvor sagaens udgående beskeder skal kontrolleres.

De kræver hverken RabbitMQ eller kørende API’er. Swagger-afprøvningerne
undersøger udvalgte forløb gennem begge services og RabbitMQ.

## Statusser

Reservationsstatus:

| Status | Betydning |
| --- | --- |
| PendingPayment | Billetten er reserveret, og betaling afventes |
| Confirmed | Reservationen er bekræftet |
| Expired | Reservationen er udløbet |

Betalingsstatus:

| Status | Betydning |
| --- | --- |
| Pending | Betalingssvar afventes |
| Paid | Betalingen har bekræftet reservationen |
| RefundPending | Tilbagebetaling afventes |
| Refunded | Tilbagebetaling er bekræftet |

## Afgrænsninger

- Betaling og tilbagebetaling er simuleret.
- Reservationer og betalinger gemmes i hukommelsen og forsvinder ved genstart.
- Dubletbeskyttelsen overlever derfor ikke genstart.
- Løsningen er undersøgt med én instans af hver service.
- Lagring og publicering af beskeder sker i separate handlinger.
- Gendannelse efter nedbrud, beskedtab og fejl under tilbagebetaling er
  ikke undersøgt.

## Stop projektet

Stop hver .NET-service med `Ctrl+C` i dens terminal.

Stop RabbitMQ med:

```powershell
docker compose down
```
