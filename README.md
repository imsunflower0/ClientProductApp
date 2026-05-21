LABORATORUL 4 - RAPORT OPTIMIZAREA PERFORMANTEI
1. Introducere
Acest raport documenteaza implementarea tehnicilor de optimizare a performantei pentru o aplicatie Windows Forms care gestioneaza contacte si produse, folosind Entity Framework 6 si SQL Server. Scopul este de a identifica si rezolva blocajele comune de performanta in accesul la baza de date.
2. Rezolvarea Problemei N+1 Query
2.1. Demonstrarea Problemei
Am creat un scenariu care evidentiaza problema N+1. In implementarea initiala, pentru a afisa toate contactele si produsele asociate, se executa o interogare pentru a obtine lista de contacte, apoi cate o interogare suplimentara pentru fiecare contact pentru a incarca produsele.
Pentru 9 contacte, am obtinut:
•	Numar total de interogari: 10 (1 pentru contacte + 9 pentru produse)
•	Timp de executie: 400 milisecunde
Aceasta problema apare din cauza Lazy Loading-ului, care incarca datele asociate doar atunci cand sunt accesate pentru prima data.
2.2. Solutia prin Eager Loading
Am rezolvat problema folosind metoda Include() din Entity Framework, care incarca toate datele necesare intr-o singura interogare SQL folosind JOIN.
In metoda LoadAllContacts(), am modificat interogarea astfel:
•	Inainte: context.Contacts.ToList()
•	Dupa: context.Contacts.Include(c => c.Products).ToList()
Rezultatul este o singura interogare SQL care combina ambele tabele, eliminand complet problema N+1.
2.3. Comparatie
Implementarea cu Eager Loading reduce numarul de interogari de la N+1 la doar 1, imbunatatind semnificativ timpul de raspuns al aplicatiei, mai ales pe masura ce numarul de inregistrari creste.
3. Analiza Performantei Indexarii
3.1. Configurarea Testului
Am populat tabela Product cu 10.000 de inregistrari pentru a testa eficienta indexurilor. Am masurat performanta a patru tipuri de interogari inainte si dupa crearea indexurilor.
3.2. Indexurile Create
Am adaugat urmatoarele indexuri in baza de date:
•	idx_product_name pe coloana PName pentru cautari dupa nume
•	idx_product_contactid pe coloana Cid pentru cautari dupa departament
•	idx_product_price pe coloana Price pentru cautari dupa pret
•	idx_product_contact_price pe coloanele (Cid, Price) pentru cautari multi-coloana
3.3. Rezultate Obtinute
Dupa crearea indexurilor, am observat imbunatatiri majore la interogarile care folosesc coloane indexate. Interogarile care anterior faceau scanari complete ale tabelei (Clustered Index Scan) au inceput sa foloseasca Index Seek, ceea ce reduce drastic numarul de pagini citite.
La interogarea dupa nume, am obtinut doar 2 citiri logice fata de scanarea completa a tabelei. La interogarile cu criterii multiple, indexul compus a permis o cautare extrem de eficienta.
Pentru cautarea dupa Cid, indexul nu a fost folosit din cauza selectivitatii scazute (doar cateva valori distincte), ceea ce demonstreaza ca indexurile nu sunt intotdeauna benefice.
4. Implementarea Paginarii
4.1. Paginarea Offset
Am implementat paginarea clasica folosind Skip() si Take() din LINQ. Aceasta metoda este simplu de implementat si functioneaza bine pentru paginile mici. Dezavantajul major este ca pentru paginile mari, baza de date trebuie sa parcurga toate inregistrarile anterioare, ceea ce duce la performante din ce in ce mai slabe.
Testele efectuate au aratat ca prima pagina se incarca rapid, dar timpul creste semnificativ pentru paginile de la sfarsit. De exemplu, pentru ultima pagina dintr-un set de 10.000 de inregistrari, timpul a fost considerabil mai mare decat pentru prima pagina.
4.2. Paginarea Keyset (Cursor-based)
Am implementat o a doua strategie de paginare bazata pe cursor, care foloseste un ID (cheia primara) pentru a determina de unde sa continue. Aceasta metoda foloseste clauza WHERE cu operatorul "mai mare decat" in loc de OFFSET.
Avantajul principal este ca performanta este constanta indiferent de pagina accesata. Dezavantajul este ca necesita un ID unic si secvential si nu permite saritura directa la o pagina anume.
4.3. Recomandari
Offset pagination este potrivita pentru aplicatii cu numar mic de inregistrari sau cand utilizatorii navigheaza doar prin primele pagini. Keyset pagination este recomandata pentru aplicatii mari, cu sute de mii de inregistrari, mai ales pentru feed-uri infinite.
5. Implementarea Caching-ului
5.1. Solutia Implementata
Am adaugat un strat de cache folosind Microsoft.Extensions.Caching.Memory pentru datele de tip read-only accesate frecvent. Produsele unui contact sunt stocate in cache cu o durata de viata de 5 minute.
5.2. Invalidarea Cache-ului
Cache-ul este invalidat automat la operatiile de adaugare, actualizare sau stergere a produselor, asigurandu-se ca utilizatorul vede intotdeauna datele cele mai recente.
5.3. Rezultate
Statisticile afisate in aplicatie arata o rata de succes a cache-ului de 80%, ceea ce demonstreaza eficienta solutiei. Primul acces la produsele unui contact genereaza un cache miss si incarcare din baza de date. Accesele ulterioare, in intervalul de 5 minute, sunt servite direct din cache, eliminand complet accesul la baza de date.
Cache hit: datele sunt livrate instantaneu din memorie.
Cache miss: se incarca din baza de date si se salveaza in cache.
Cache evict: datele sunt eliminate la actualizare sau dupa expirarea TTL.
6. Optimizarea Operatiilor in Masa
6.1. Cele Trei Abordari Testate
Am comparat trei strategii pentru actualizarea in masa a preturilor produselor cu 10%.
Prima abordare foloseste actualizari individuale, incarcand toate entitatile in memorie si modificandu-le pe rand. Aceasta metoda este simpla si flexibila, dar foarte ineficienta pentru volume mari de date, deoarece genereaza multe interogari individuale.
A doua abordare foloseste o comanda SQL directa de tip UPDATE. Este cea mai rapida pentru operatii simple, deoarece toata munca se face la nivelul bazei de date. Dezavantajul este lipsa de flexibilitate si faptul ca nu beneficiaza de validarile si evenimentele Entity Framework.
A treia abordare foloseste actualizari in batch, unde modificarile sunt salvate in grupe de cate 50 de inregistrari. Aceasta metoda ofera un compromis bun intre performanta si flexibilitate, reducand numarul de accese la baza de date fara a sacrifica complet controlul oferit de Entity Framework.
6.2. Concluzii
Pentru operatii simple, interogarea SQL directa este cea mai rapida. Pentru scenarii complexe care necesita logica de business sau validari, batch update este recomandat. Actualizarile individuale trebuie evitate pentru volume mari de date.
7. Caching-ul Prepared Statements
7.1. Demonstratie
Am comparat doua abordari pentru executia repetata a aceleiasi interogari: una care creeaza un nou statement de fiecare data si una care reutilizeaza acelasi statement.
Reutilizarea prepared statements permite bazei de date sa compileze planul de executie o singura data si sa il refoloseasca pentru toate executile ulterioare. Acest lucru reduce semnificativ timpul total de executie.
7.2. Rezultate
Testul cu 1000 de executii a aratat ca reutilizarea prepared statements este considerabil mai rapida, deoarece elimină suprasarcina de parsare si compilare a interogarii pentru fiecare executie.
8. Best Practices pentru Conexiunea la Baza de Date
8.1. Connection Pooling
Am demonstrat beneficiul connection pooling-ului prin testarea a 100 de conexiuni consecutive cu si fara pooling. Rezultatele au aratat o imbunatatire semnificativa a timpului de raspuns atunci cand pooling-ul este activat.
Pooling-ul functioneaza prin mentinerea unui set de conexiuni deschise care pot fi reutilizate, evitand suprasarcina crearii unei noi conexiuni pentru fiecare cerere.
8.2. Securitatea Connection String-ului
Recomand externalizarea connection string-ului in fisierul de configurare (App.config) si utilizarea variabilelor de mediu pentru server, nume baza de date, utilizator si parola. Aceasta practica evita hardcodarea credentialelor in codul sursa.
8.3. Configurarea Connection Pool-ului
Setarile optime pentru pool includ:
•	Dimensiune maxima a pool-ului bazata pe numarul de core-uri si workload-ul anticipat
•	Valoarea minima pentru a mentine un numar de conexiuni pregatite
•	Timeout-uri adecvate pentru a evita conexiunile blocate
•	MaxLifetime pentru a reimprospata periodic conexiunile
9. Lectii Invatate
Aceasta lucrare de laborator mi-a oferit o perspectiva practica asupra importantentei optimizarii interogarilor si a accesului la baza de date.
Am invatat ca problema N+1 este foarte des intalnita si usor de rezolvat prin Eager Loading. Indexurile sunt esentiale pentru performanta, dar nu sunt intotdeauna benefice - trebuie alese cu grija in functie de tipul interogarilor.
Paginarea keyset este superioara offset pentru aplicatii mari, iar caching-ul imbunatateste dramatic experienta utilizatorului pentru datele accesate frecvent.
Operatiile in masa trebuie realizate la nivelul bazei de date ori de cate ori este posibil, iar prepared statements sunt o tehnica simpla dar eficienta pentru interogarile repetitive.

