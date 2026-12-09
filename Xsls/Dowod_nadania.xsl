<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="html" indent="yes" encoding="UTF-8" />

  <xsl:template name="format-date">
    <xsl:param name="datetime" />
    <xsl:if test="string-length(normalize-space($datetime)) &gt; 0">
      <xsl:choose>
        <xsl:when test="contains($datetime, 'T')">
          <xsl:value-of select="substring($datetime,1,10)" />
          <xsl:text> </xsl:text>
          <xsl:value-of select="substring($datetime,12,8)" />
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="$datetime" />
        </xsl:otherwise>
      </xsl:choose>
    </xsl:if>
  </xsl:template>

  <xsl:template name="row">
    <xsl:param name="label" />
    <xsl:param name="value" />
    <xsl:if test="string-length(normalize-space($value)) &gt; 0">
      <tr>
        <th><xsl:value-of select="$label" /></th>
        <td><xsl:value-of select="$value" /></td>
      </tr>
    </xsl:if>
  </xsl:template>

  <xsl:template name="render-address">
    <xsl:param name="node" />
    <table class="compact-table">
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Nazwa'" />
        <xsl:with-param name="value" select="$node/*[local-name()='Nazwa']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Nazwa cd.'" />
        <xsl:with-param name="value" select="$node/*[local-name()='Nazwa2']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Ulica'" />
        <xsl:with-param name="value" select="$node/*[local-name()='Ulica']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Numer domu'" />
        <xsl:with-param name="value" select="$node/*[local-name()='NumerDomu']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Numer lokalu'" />
        <xsl:with-param name="value" select="$node/*[local-name()='NumerLokalu']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Miasto'" />
        <xsl:with-param name="value" select="$node/*[local-name()='Miasto']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Kod pocztowy'" />
        <xsl:with-param name="value" select="$node/*[local-name()='KodPocztowy']" />
      </xsl:call-template>
      <xsl:call-template name="row">
        <xsl:with-param name="label" select="'Kraj'" />
        <xsl:with-param name="value" select="$node/*[local-name()='Kraj']" />
      </xsl:call-template>
    </table>
  </xsl:template>

  <xsl:template match="/">
    <html>
      <head>
        <meta charset="UTF-8" />
        <title>Dowód Nadania</title>
        <style>
          @page { size: A4 portrait; margin: 10mm; }

		  html, body {
			margin: 0;
			padding: 0;
			max-width: 100%;
			overflow-x: hidden;
			box-sizing: border-box;
			font-family: Arial, sans-serif;
			font-size: 12px;
			line-height: 1.3;
			color: #111;
			background: #fff;
		  }

		  *, *::before, *::after { box-sizing: inherit; }

          h1 {
            margin: 0 0 10px 0;
            font-size: 22px;
            font-weight: 700;
            color: #163d66;
          }

          h2 {
            margin: 12px 0 6px 0;
            padding: 0;
            font-size: 18px;
            font-weight: 700;
            color: #163d66;
            background: transparent;
            border: none;
          }

          table {
            border-collapse: collapse;
            width: 100%;
            margin-bottom: 10px;
            table-layout: fixed;
            box-shadow: none;
            background: #fff;
          }

          th, td {
            border: 0;
            padding: 6px 8px;
            text-align: left;
            vertical-align: top;
            word-wrap: break-word;
            background: #fff;
          }
		  
		    .data-table,
			  .compact-table {
				width: 99.6%; 
				max-width: 99.6%;
			  }

          .data-table th, .data-table td,
          .compact-table th, .compact-table td {
            border: 1px solid #9faab5;
          }

          .two-col {
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 10px;
            margin-bottom: 10px;
          }

          .compact-table { margin: 0; }

          .avoid-break {
            page-break-inside: avoid;
            break-inside: avoid;
          }
        </style>
      </head>
      <body>
        <h1>Dowód nadania</h1>
        <xsl:choose>
          <xsl:when test="/*[local-name()='DowodNadania']">
            <xsl:apply-templates select="/*[local-name()='DowodNadania']" />
          </xsl:when>
          <xsl:otherwise>
            <p>Wybrano niewłaściwy szablon.</p>
          </xsl:otherwise>
        </xsl:choose>
      </body>
    </html>
  </xsl:template>

  <xsl:template match="*[local-name()='DowodNadania']">
    <div class="avoid-break">
      <table class="data-table">
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Id potwierdzenia'" />
          <xsl:with-param name="value" select="*[local-name()='IdPotwierdzenia']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Id przesyłki'" />
          <xsl:with-param name="value" select="*[local-name()='IdPrzesylki']" />
        </xsl:call-template>
		<xsl:if test="string-length(normalize-space(*[local-name()='NumerNadania'])) &gt; 0">
		  <tr>
			<th>Numer nadania</th>
			<td>
			  <a target="_blank" rel="noopener noreferrer">
				<xsl:attribute name="href">
				  <xsl:value-of select="concat('https://emonitoring.poczta-polska.pl/?numer=', normalize-space(*[local-name()='NumerNadania']))"/>
				</xsl:attribute>
				<xsl:value-of select="*[local-name()='NumerNadania']"/>
			  </a>
			</td>
		  </tr>
		</xsl:if>

        <!-- pominięto: IdUmowy, MiejsceNadania, TypDowodu, KodDowodu -->

        <tr>
          <th>Data nadania</th>
          <td>
            <xsl:call-template name="format-date">
              <xsl:with-param name="datetime" select="*[local-name()='DataNadania']" />
            </xsl:call-template>
          </td>
        </tr>
        <tr>
          <th>Data utworzenia dowodu</th>
          <td>
            <xsl:call-template name="format-date">
              <xsl:with-param name="datetime" select="*[local-name()='DataUtworzeniaDowodu']" />
            </xsl:call-template>
          </td>
        </tr>

        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Nadawca ADE'" />
          <xsl:with-param name="value" select="*[local-name()='NadawcaADE']" />
        </xsl:call-template>
      </table>
    </div>

    <div class="avoid-break two-col">
      <div>
        <h2>Nadawca</h2>
        <xsl:call-template name="render-address">
          <xsl:with-param name="node" select="*[local-name()='Nadawca']" />
        </xsl:call-template>
      </div>
      <div>
        <h2>Adresat</h2>
        <xsl:call-template name="render-address">
          <xsl:with-param name="node" select="*[local-name()='Adresat']" />
        </xsl:call-template>
      </div>
    </div>

    <div class="avoid-break">
      <h2>Parametry przesyłki</h2>
      <table class="data-table">
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Potwierdzenie odbioru'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='PotwierdzenieOdbioru']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Format'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='Format']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Kategoria'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='Kategoria']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Typ druku'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='TypDruku']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Typ zadruku'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='TypZadruku']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Zwrot'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='Zwrot']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Ilość plików'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='IloscPlikow']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Ilość kartek'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='IloscKartek']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Przesyłka na zasadach specjalnych'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='PrzesylkaNaZasadachSpecjalnych']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Informacje nadawcy'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='InformacjeNadawcy']" />
        </xsl:call-template>
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Strefa listowa'" />
          <xsl:with-param name="value" select="*[local-name()='ParametryPrzesylki']/*[local-name()='StrefaListowa']" />
        </xsl:call-template>
      </table>
    </div>

    <div class="avoid-break">
      <table class="data-table">
        <xsl:call-template name="row">
          <xsl:with-param name="label" select="'Podpis'" />
          <xsl:with-param name="value" select="*[local-name()='Podpis']" />
        </xsl:call-template>
      </table>
    </div>
  </xsl:template>
</xsl:stylesheet>