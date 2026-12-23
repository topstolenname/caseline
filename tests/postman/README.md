# Postman collection

`caseline.postman_collection.json` follows one synthetic complaint from the
public form, through intake, to the audit log (34 requests). On the way it sends
what each role may *not* do, straight to the server, and checks that the server
refuses it. Postman is a KITS 8300 approved product.

Caseline has no API. These are the same pages and forms a browser uses, so each
request that changes something first reads a page for its anti-forgery token.

## Run it

1. Start Caseline with an empty database (see the main README).
2. In Postman, import the collection. In **Settings**, turn off **SSL
   certificate verification**, because the local certificate is self-signed.
3. In the collection's **Variables**, set the *current value* of `demoPassword`
   to `CASELINE_DEMO_PASSWORD` from your `.env`. Current values stay on your
   machine and are not exported.
4. Select **Run collection** and keep the order.

It signs in as `intake.demo` and `auditor.demo`. The first run sets up their
authenticator keys and keeps them in the collection's variables, so later runs
work too. If you have already set up either account with a real app, start from
an empty database (`docker compose down -v`).

The keys and the password are only for the demo accounts on your machine. Do not
commit a copy of the collection exported after a run.

## What it is not

It is a guided tour, not the test suite, and CI does not run it. `dotnet test`
checks all of this and much more on every pull request.
