# Kaavioeditori

Kaavioeditori on suomenkielinen Windows-sovellus yksinkertaisten kaavioiden piirtämiseen. Yhdistä laatikoita nuolilla, lisää tekstiä ja tallenna valmis kaavio PNG-kuvaksi.

## Lataa ja käynnistä

Sovellus käyttää Windows PowerShelliä ja Windows Formsia. Erillistä asennusta ei tarvita.

1. Valitse GitHubissa **Code → Download ZIP** ja pura paketti omaan kansioonsa. Jos käytät Gitiä, voit sen sijaan kloonata arkiston komennolla `git clone https://github.com/aittovahe/kaavioeditori.git`.
2. Avaa kansio ja kaksoisnapsauta tiedostoa **Käynnistä kaavioeditori.cmd**. Pidä `Kaavio.ps1` ja `Kaavio.cs` samassa kansiossa käynnistimen kanssa.

Jos PowerShell ilmoittaa estäneensä ZIP-paketista puretun komentosarjan, avaa lataamasi ZIP-tiedoston **Ominaisuudet**, valitse **Poista esto**, jos valinta näkyy, ja pura paketti uudelleen.

## Piirrä kaavio

Avaa työkaluvalikko klikkaamalla piirtoaluetta hiiren oikealla painikkeella. Valitse työkalu klikkaamalla sitä tai selaa vaihtoehtoja hiiren rullalla ja vahvista valinta Enterillä. Esc sulkee valikon.

| Työkalu | Käyttö |
| --- | --- |
| **Laatikko** | Vedä hiiren vasen painike pohjassa laatikon yhdestä kulmasta vastakkaiseen kulmaan. |
| **Nuoli** | Piirrä vapaalla kädellä vasen painike pohjassa. Kun vapautat painikkeen, ohjelma piirtää suoran nuolen vedon alku- ja loppupisteen välille. Nuolenkärki tulee kohtaan, jossa vapautit painikkeen. |
| **Teksti** | Klikkaa kankaalla kohtaa, johon haluat tekstin. Kirjoita teksti ja vahvista Enterillä. Esc peruuttaa tekstin lisäämisen. |

## Kumoa, aloita alusta tai tallenna

- **Kumoa** peruu viimeisimmän toiminnon. Vieressä oleva **Tee uudelleen** palauttaa kumotun toiminnon.
- **Uusi** tyhjentää piirtoalueen. Myös tyhjennyksen voi kumota.
- **Tallenna kuva** tallentaa koko piirtoalueen PNG-tiedostoksi. Tallenna valmis kaavio ennen kuin suljet ohjelman. PNG on valmis kuva, ja kaavion muokkaushistoria on käytettävissä ohjelman ollessa auki.
