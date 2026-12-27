using Kitbelt.Tools.Sql;

namespace Kitbelt.Tools.Tests;

public class SqlToolTests
{
    [Fact]
    public void Formats_a_query() => Assert.Equal(
        """
        -- users
        WITH a AS (
          SELECT id, name
          FROM users
          WHERE active = 1
            AND created_at > now() - INTERVAL '1 day'
            AND country IN ('de', 'eg', 'us')
        ),
        b AS (SELECT 1)
        SELECT
          a.id,
          a.name AS "Name", -- as shown
          count(*) AS orders,
          CASE
            WHEN a.x = 1 THEN 'one'
            WHEN a.x BETWEEN 2 AND 5 THEN 'some'
            ELSE 'a very long text that goes on'
          END kind
        FROM a
        LEFT JOIN orders o ON o.user_id = a.id AND o.total > -5
        -- only some
        WHERE (
            a.id IN (
              SELECT user_id
              FROM vip
              WHERE level > 3 AND something_else_is_long = 'value of it'
            )
            OR a.name LIKE 'A%'
          )
          AND o.data->>'k' = 'v'
        GROUP BY a.id, a.name
        ORDER BY 3 DESC NULLS LAST
        LIMIT 10;

        DELETE FROM t
        WHERE id = 1
        """.ReplaceLineEndings("\n"),
        SqlTool.Tool.With("""
            -- users
            with a as (select id, name from users where active=1 and created_at>now()-interval '1 day' and country in ('de','eg','us')), b as (select 1)
            select a.id, a.name as "Name", -- as shown
            count(*) as orders, case when a.x=1 then 'one' when a.x between 2 and 5 then 'some' else 'a very long text that goes on' end kind
            from a left join orders o on o.user_id=a.id and o.total > -5
            -- only some
            where (a.id in (select user_id from vip where level>3 and something_else_is_long = 'value of it' ) or a.name like 'A%') and o.data->>'k'='v'
            group by a.id,a.name order by 3 desc nulls last limit 10; delete from t where id=1
            """).Text);

    [Theory]
    [InlineData("select 1", "SELECT 1")]
    [InlineData("select * from t", "SELECT *\nFROM t")]
    [InlineData("select t.*,a*b,(a+b)*-1 from t", "SELECT t.*, a * b, (a + b) * -1\nFROM t")]
    [InlineData("select a::text, b :: int from t", "SELECT a::text, b::int\nFROM t")]
    [InlineData("select a- -1", "SELECT a - -1")]
    [InlineData("select x is distinct from y", "SELECT x IS DISTINCT FROM y")]
    [InlineData("select extract(year from d) from t for update", "SELECT extract(year FROM d)\nFROM t for UPDATE")]
    [InlineData("insert into t(a) values(1) on conflict (a) do update set a=2", "INSERT INTO t(a)\nVALUES (1)\nON CONFLICT (a) DO UPDATE SET a = 2")]
    [InlineData("update t set a=1,b=2 where c=3", "UPDATE t\nSET a = 1, b = 2\nWHERE c = 3")]
    [InlineData("select 'it''s', E'a\\'b', N'x', `a b`, [c d], $$ x; y $$, $1, :id, @id", "SELECT 'it''s', E'a\\'b', N'x', `a b`, [c d], $$ x; y $$, $1, :id, @id")]
    [InlineData("select 'it\\'s' from t", "SELECT 'it\\'s'\nFROM t")]
    [InlineData("select 'C:\\' from t", "SELECT 'C:\\'\nFROM t")]
    [InlineData("select set.x, t.order from t", "SELECT set.x, t.order\nFROM t")]
    [InlineData("select 1.5e-3, .5, 1e10", "SELECT 1.5e-3, .5, 1e10")]
    [InlineData("select * from {{ ref('orders') }} where a={b}", "SELECT *\nFROM {{ ref('orders') }}\nWHERE a = {b}")]
    [InlineData("select left(a,1) from t left join u using(id)", "SELECT left(a, 1)\nFROM t\nLEFT JOIN u USING (id)")]
    [InlineData("select 1 union all select 2", "SELECT 1\nUNION ALL\nSELECT 2")]
    [InlineData("create table t (a timestamp with time zone)", "CREATE TABLE t (a timestamp with time zone)")]
    [InlineData("create view v as select 1", "CREATE VIEW v AS\nSELECT 1")]
    [InlineData("select 1 -- one\n, 2 /* two */ from t", "SELECT\n  1 -- one\n  ,\n  2 /* two */\nFROM t")]
    [InlineData("select 1 -- one", "SELECT\n  1 -- one")]
    [InlineData("-- nothing", "-- nothing")]
    [InlineData(";;", ";\n\n;")]
    [InlineData("case", "CASE")]
    public void Knows_the_databases(string sql, string result) => Assert.Equal(result, SqlTool.Tool.With(sql).Text);

    [Fact]
    public void Writes_it_as_chosen() => Assert.Equal(
        "select a\nfrom t\nwhere aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa = 1\n\tand bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb = 2",
        SqlTool.Tool.With(
            "select a from t where aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa=1 and bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb=2",
            ("keywords", "Keep"), ("indent", "Tabs")).Text);

    [Theory]
    [InlineData("select (1", "This ( is never closed.", 7)]
    [InlineData("select 1)", "This ) closes a bracket that was never opened.", 8)]
    [InlineData("select 'a", "This ' is never closed.", 7)]
    [InlineData("select /* a", "This comment is never closed with */.", 7)]
    [InlineData("select $$ a", "This $$ is never closed with another one.", 7)]
    [InlineData("select [a", "This [ is never closed.", 7)]
    public void Says_what_is_never_closed(string sql, string problem, int position)
    {
        var ran = SqlTool.Tool.With(sql);

        Assert.Equal((problem, position), (ran.Problem?.Message, ran.Problem?.Position));
    }

    /// <summary>Whatever it gets, only spaces and the case of letters change.</summary>
    [Fact]
    public void Never_changes_what_a_query_does()
    {
        string[] pieces =
        [
            "select", "from", "where", "and", "or", "between", "join", "left join", "on", "case", "when", "then", "end", "(", ")", "(", ")", ",", ";",
            ".", "a", "b1", "'x y'", "\"Q\"", "1.5", "-", "+", "*", "=", "::", "->>", "-- note\n", "/* c */", "/* d\n e */", "\n-- line\n", "\n", ":id", "with",
            "as", "group by", "order by", "union", "update", "set", "insert into", "values", "[1, 2]", "@x", "?", "||", "<", "distinct", "is", "not", "%", "&&",
        ];
        var random = new Random(27);
        var tried = 0;

        for (var i = 0; i < 20_000; i++)
        {
            var sql = string.Concat(Enumerable.Range(0, random.Next(1, 40)).Select(_ => pieces[random.Next(pieces.Length)] + (random.Next(4) == 0 ? "" : " ")));
            var ran = SqlTool.Tool.With(sql);

            if (ran.Problem is not null)
            {
                continue;
            }

            tried++;
            Assert.True(Tokens(sql) == Tokens(ran.Text), $"Something is lost or new for: {sql}\n---\n{ran.Text}");
            // A comment can find another place the second time, because it stands on another line then.
            Assert.True(sql.Contains("--") || sql.Contains("/*") || ran.Text == SqlTool.Tool.With(ran.Text).Text, $"Twice isn't the same for: {sql}\n---\n{ran.Text}\n---\n{SqlTool.Tool.With(ran.Text).Text}");
        }

        Assert.True(tried > 3_000, $"Only {tried} were whole.");
    }

    [Fact]
    public void Is_quick_with_a_large_script()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        SqlTool.Tool.With(string.Concat(Enumerable.Repeat("insert into t (a, b, c) values (1, 'two', null);\n", 20_000)));
        SqlTool.Tool.With("select " + string.Join(',', Enumerable.Range(0, 100_000)));
        SqlTool.Tool.With(new string('(', 299) + new string(')', 299));
        Assert.NotNull(SqlTool.Tool.With(new string('(', 100_000)).Problem);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"It took {clock.Elapsed}.");
    }

    private static string Tokens(string sql) => string.Join('\u0001', SqlTokens.Of(sql).Select(token => token.Text.ToLowerInvariant()));
}
