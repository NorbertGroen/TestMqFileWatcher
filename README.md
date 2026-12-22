# Installatie TestMqFileWatcher
1. Maak de doelqueue aan en geef de MQ-gebruiker CONNECT/INQ op de queue manager en PUT/INQ op de queue; zorg dat de channel de verbinding toestaat.
1. Run `.\deploy.ps1`; de service wordt geinstalleerd in `D:\Watcher\TestMqFileWatcher` en blijft gestopt, ook bij updates. Neem bij 
1. verhuizing je bestaande `appsettings.json` vooraf over naar deze map.
1.Vul `QueueManager.Password` in `D:\Watcher\TestMqFileWatcher\appsettings.json` in.
1. Start de service met `Start-Service TestMqFileWatcher`.
1. Testen: plaats een testbestand in de map `D:\Watcher\Ukv`
1. Verwijderen: run `.\undeploy.ps1`; dit verwijdert de service en de volledige map `D:\Watcher\TestMqFileWatcher`, inclusief configuratie. Met `-WhatIf` bekijk je de acties zonder wijzigingen.
   
