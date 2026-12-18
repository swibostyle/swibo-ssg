# 本の書き出し（EPUB）

サイトと同じ形のプロジェクトから、電子書籍（EPUB 3）を書き出す。`SwiboStyle.Ssg.Epub` が受け持つ。

## ねらい

- 本のプロジェクトを、サイトのプロジェクトと同じ見た目にする。ページは `Pages/` に Markdown と Razor で置き、
  部品は `Components/` に置き、`Program.cs` が組み立てる。
- 本に固有の決まり（XML として読まれること、1 ページが 1 ファイルであること、目録が要ること）は、書き出すときに吸収する。
  原稿とレイアウトは、ウェブのページと同じ書き方のままにする。
- 読む側の環境が受け付けないものは、黙って通さず、ビルドを止める。本は配った後に直せない。

## プロジェクトの形

```
Book/
├── Components/        レイアウトと、コラムなどの部品
├── Pages/
│   ├── xhtml/         本文。chapter-1.md、Column.md.razor（部品を使う Markdown）、Colophon.razor
│   ├── style/         スタイルシート
│   └── image/         画像
└── Program.cs
```

```csharp
await using var site = StaticSite.CreateBuilder().Build();
var chapters = site.MapMarkdownPages<ChapterPage>("Pages", options, typeof(Book).Assembly);
site.MapPages("/", "Pages/", typeof(Book).Assembly);
site.MapFiles("/", "Pages", file => !file.EndsWith(".md") && !file.EndsWith(".razor"));

await site.WriteEpubAsync("dist/book.epub", new EpubBook
{
    Title = "…", Identifier = "urn:uuid:…", Language = "ja",
    PageProgression = EpubPageProgression.RightToLeft,
    Spine = [new("/xhtml/cover/", "表紙") { Landmark = "cover" }, .. EpubSpineItem.FromDocuments(chapters)],
});
```

本は、サイトの出力の別の書き出し方である。`GenerateAsync` がディレクトリに書くものを、`WriteEpubAsync` は 1 つの EPUB にまとめる。
本のための別の組み立て方を作らなかったのは、ページ・生成する出力・ファイルの写しという 3 つの出力の種類が、本でもそのまま要るからである。
見本は `samples/book/` にある。

求められたときの描画（`SsgApp`）は使わない。本には配信のときに動くものが無いので、静的なサイトの入口（`StaticSite`）だけで足りる。

## 書き出すときに変えること

### 1 ページを 1 ファイルにする

サイトはページをディレクトリで配る（`/xhtml/chapter-1/` は `xhtml/chapter-1/index.html`）。本は 1 ページが 1 ファイルなので、
`xhtml/chapter-1.xhtml` に置く。ページの中の参照（`href`・`src`・`poster`・`xlink:href`）は、サイトのパスとして解決してから、
本の中のファイルへの相対パスに書き換える。

- 原稿とレイアウトは、ウェブと同じく `/style/book.css` や `chapter-2.md` と書けばよい。
- 行き先が本の中に無い参照は、ビルドを止める。外への参照（`https:` など）とページ内の参照（`#…`）は、そのまま残す。
- スタイルシートの中の `url(...)` は書き換えない。スタイルシートからの相対パスで書く。

### XML として読める形にする

EPUB の本文は XHTML で、XML として読まれる。描画の結果は HTML なので、次のように扱う。

- 描画の部品は、中身の無い要素を `<br>`、値の無い属性を `hidden` と書く。ソースに `<br />` と書いても変わらない。
  この 2 つだけは、書き出すときに閉じる（`<br />`、`hidden=""`）。
- それ以外は、XML として読めることを求める。読めなければ、ファイルと行を示して止める。
  HTML を寛容に読む部品は入れなかった。依存が増えるうえ、閉じ忘れを黙って直すと、意図と違う入れ子のまま本になる。
- 要素は XHTML の名前空間に入れる。`svg` と `math` の中は、それぞれの名前空間に入れる。
- `epub:type` は、名前空間の宣言を書かなくても使える。`&nbsp;` など、よく使う名前つきの文字参照も読める。
- 原稿に残る `markdown="1"` は取り除く。
- 中身の無い要素（`<div></div>`）は、開始と終了のタグを分けて書く。古い読み取り側が `<div />` を閉じていないものと読むことがあるため。

### 目録と目次を作る

- パッケージ文書（`package.opf`）は、本の記述（`EpubBook`）と、書き出したファイルから作る。
  ファイルの種類は拡張子から決め、本が持てない種類のファイルがあれば止める。
  ページが SVG・MathML・スクリプトを含むときは、その印（`properties`）を付ける。
- 読む順番（`Spine`）は、`Program.cs` が並べる。並べなかったページは、その後ろに、登録の順で続く。
- 目次（`nav.xhtml`）は、読む順番のうち、目次に載せると印を付けたページから作る。本の節目（表紙・本文の始まり）も、ここから作る。
- Markdown のメタデータから読む順番を作る関数（`EpubSpineItem.FromDocuments`）は、前身の道具の原稿が使っていたキー
  （`displayOrder`・`isNavigationItem`・`isGuideItem`・`epubType`・`epubPageProperty`）を読む。原稿を書き直さずに移せるようにするため。
  キーの意味を決めているのはこの関数だけで、中核はメタデータの意味を決めない。
- 更新日時（`Modified`）を与えると、同じ入力から同じバイト列の EPUB ができる。ZIP の中の日時にも同じ値を使う。

中身は、既定で `item/` の下に置く。`mimetype` は、決まりのとおり、先頭に、圧縮せずに置く。

## 向き先による出し分け

電子書籍と印刷では、表紙や奥付が違い、スタイルシートも違う。原稿のほとんどは同じなので、ひとつのプロジェクトから両方を作る。

```csharp
var builder = StaticSite.CreateBuilder();
builder.Target = BuildConfiguration.Of() == "Print" ? "print" : "epub";
await using var site = builder.Build();
```

- 向き先（`Target`）は、ただの名前である。何という名前の向き先があるかは、本が決める。
- ページは、自分がどの向き先のものかを言える。Markdown はメタデータの欄の `includeIf`・`excludeIf`（名前か、名前の並び）、
  コンポーネントは `@attribute [IncludeIf("print")]`・`[ExcludeIf("print")]`。言わないページは、どの向き先にも入る。
- `includeIf` を書いたページは、向き先を決めていないサイトには入らない。「この向き先のときだけ」と書いたものを、黙って入れないためである。
- 名前は、大文字と小文字を区別せずに比べる。ビルド構成の名前（`Print`）をそのまま向き先にしてもよい。
- 外したページは、マップされない。どこからもリンクされていないページが、本に紛れ込むことが無い。

向き先をビルド構成から選ぶのは、`dotnet run -c Print` という、.NET の利用者が既に知っている切り替え方に乗るためである。
.NET SDK は、ビルド構成の名前をアセンブリに書き込むので（`AssemblyConfigurationAttribute`）、`BuildConfiguration.Of()` はそれを読むだけで、
ビルドの仕組みを足していない。プロジェクトには、構成の名前を `<Configurations>Debug;Release;Print</Configurations>` と並べておく。
スタイルシートの切り替えや、読む順番の違いは、本の `Program.cs` とレイアウトが、同じ名前を見て決める。見本の本は、`-c Print` で奥付とスタイルシートが変わる。

印刷版も EPUB として書き出す。組版の道具には、EPUB を読んで PDF にするものがあるので、PDF のための別の書き出し方は作っていない。

## 確かめ方

テストは、ZIP の並び、パッケージ文書と目次の中身、参照の書き換え、止めるべき入力を見る。
規格への適合は EPUBCheck で確かめる。見本の本は、EPUBCheck 5.3.0 でエラーも警告も無い。
EPUBCheck は Java の道具なので、パッケージにも CI にも入れていない。手元で、書き出した EPUB に対して走らせる。

## まだ無いもの

- 読む側が描けない文字（絵文字、合成済みの形が無い結合文字）を画像に替えること（[サイトの組み立て](site-builder.md)の「まだ決めていないこと」）
- 固定レイアウトの本、表紙のページの自動生成、著者の役割や読みなどの細かいメタデータ
- スタイルシートの中の参照の検査
- PDF の書き出しと、EPUBCheck をビルドに組み込むこと。別の道具に頼るので、別のリポジトリに置く
