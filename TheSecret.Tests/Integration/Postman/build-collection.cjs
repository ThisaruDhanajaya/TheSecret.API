const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const [fixtureFile, specFile, directory] = process.argv.slice(2);
const fixture = JSON.parse(fs.readFileSync(fixtureFile, 'utf8'));
const spec = JSON.parse(fs.readFileSync(specFile, 'utf8'));
const groups = new Map();
const coverage = new Set();
let sequence = 0;
let group = '';
const num = name => '$NUMBER:' + name;
const range = '?start={{start}}&end={{end}}';
const body = value => JSON.stringify(value, null, 2).replace(/"\$NUMBER:(\w+)"/g, '{{$1}}');
function add(label, method, route, expected, options = {}) {
  const expectedCodes = Array.isArray(expected) ? expected : [expected];
  const scripts = [
    `pm.test(${JSON.stringify(label + ' — expected HTTP ' + expectedCodes.join('/'))}, function () { pm.expect(${JSON.stringify(expectedCodes)}).to.include(pm.response.code); });`,
    ...(options.checks || []).map(code => `if (${JSON.stringify(expectedCodes)}.includes(pm.response.code)) { ${code} }`)
  ];
  if (options.save) scripts.push(`if (pm.response.code < 300) { try {const j=pm.response.json(); pm.collectionVariables.set(${JSON.stringify(options.save[0])}, ${options.save[1]});} catch(e) {} }`);
  const request = {method, header:[], url:'{{baseUrl}}' + route, auth:{type:'noauth'}};
  if (options.auth) request.auth = {type:'bearer',bearer:[{key:'token',value:'{{'+options.auth+'Token}}',type:'string'}]};
  if (options.body !== undefined) {
    request.header.push({key:'Content-Type',value:'application/json'});
    request.body={mode:'raw',raw:body(options.body),options:{raw:{language:'json'}}};
  }
  if (options.upload) request.body={mode:'formdata',formdata:[{key:'file',type:'file',src:fixture.values.imagePath}]};
  const template = route.split('?')[0]
    .replace(/{{fixtureProductId}}/g,'{productId}').replace(/{{imageId}}|{{uploadedImageId}}/g,'{imageId}')
    .replace(/{{commerceOrderId}}|{{cancelOrderId}}/g,'{orderId}')
    .replace(/{{cartItemId}}/g,'{itemId}').replace(/{{deliveryId}}/g,'{deliveryId}')
    .replace(/{{\w+}}/g,'{id}');
  const canonical = method + ' ' + template.toLowerCase();
  coverage.add(canonical);
  const item={name:String(++sequence).padStart(3,'0')+' — '+label,request,event:[{listen:'test',script:{type:'text/javascript',exec:scripts}}],description:'Coverage: '+canonical};
  if(!groups.has(group)) groups.set(group,[]);
  groups.get(group).push(item);
}
const check = (name, expression) => `pm.test(${JSON.stringify(name)},function(){${expression}});`;
const address={recipientName:'Postman Customer',phoneNumber:'0112345678',addressLine1:'Test address',city:'Kurunegala',postalCode:'60000',isDefault:true};
const product={name:'Postman test product',description:'Isolated SQL CRUD fixture',price:1250,stockQuantity:8,sku:'POSTMAN-001',categoryId:num('fixtureCategoryId'),isCustomizable:false,isActive:true};
const category={name:'Postman Category',description:'CRUD test',slug:'postman-category',imageUrl:'/images/test.png',displayOrder:2};
const banner={title:'Postman banner',subtitle:'Isolated test',imageUrl:'/images/test.png',linkUrl:'/products',buttonText:'Shop',displayOrder:1,startsAt:'{{bannerStart}}',expiresAt:'{{bannerEnd}}'};
const coupon={code:'POSTMAN10',discountType:'Percentage',discountValue:10,minimumOrderAmount:1000,maximumDiscountAmount:1000,usageLimit:100,perCustomerLimit:2,startsAt:'{{bannerStart}}',expiresAt:'{{bannerEnd}}'};
const review={orderId:num('orderId'),rating:5,comment:'Postman verified-purchase test'};

group='01 Authentication';
add('Register a new Customer','POST','/api/auth/register',201,{body:{fullName:'Postman New Customer',email:'{{registrationEmail}}',password:'{{customerPassword}}'},checks:[check('Public registration creates Customer',`pm.expect(pm.response.json().role).to.eql('Customer');`)]});
add('Duplicate registration','POST','/api/auth/register',409,{body:{fullName:'Postman New Customer',email:'{{registrationEmail}}',password:'{{customerPassword}}'}});
add('Admin JWT token','POST','/api/auth/token',200,{body:{email:'{{adminEmail}}',password:'{{adminPassword}}'},save:['adminToken','j.accessToken'],checks:[check('Admin role',`pm.expect(pm.response.json().user.role).to.eql('Admin');`)]});
add('Customer JWT token','POST','/api/auth/token',200,{body:{email:'{{customerEmail}}',password:'{{customerPassword}}'},save:['customerToken','j.accessToken']});
add('Other Customer JWT token','POST','/api/auth/token',200,{body:{email:'{{otherEmail}}',password:'{{customerPassword}}'},save:['otherToken','j.accessToken']});
add('Incorrect credentials','POST','/api/auth/token',401,{body:{email:'{{adminEmail}}',password:'IncorrectPassword123!'}});
add('Authenticated profile','GET','/api/auth/me',200,{auth:'customer',checks:[check('Correct customer',`pm.expect(pm.response.json().email).to.eql(pm.collectionVariables.get('customerEmail'));`)]});
add('Anonymous profile denied','GET','/api/auth/me',401);

group='02 Categories';
add('Create category as Admin','POST','/api/categories',201,{auth:'admin',body:category,save:['categoryId','j.id']});
add('List public categories','GET','/api/categories',200,{checks:[check('Category list',`pm.expect(pm.response.json()).to.be.an('array').that.is.not.empty;`)]});
add('Get category','GET','/api/categories/{{categoryId}}',200);
add('Update category','PUT','/api/categories/{{categoryId}}',200,{auth:'admin',body:{...category,name:'Postman Category Updated'}});
add('Customer cannot create category','POST','/api/categories',403,{auth:'customer',body:category});
add('Optional category description omitted','POST','/api/categories',201,{auth:'admin',body:{name:'Optional Description',slug:'optional-description',displayOrder:3}});

group='03 Products';
add('List products','GET','/api/Products',200);
add('Create product','POST','/api/Products',201,{auth:'admin',body:product,save:['productId','j.id']});
add('Get product','GET','/api/Products/{{productId}}',200);
add('Update product','PUT','/api/Products/{{productId}}',200,{auth:'admin',body:{...product,name:'Postman Product Updated',price:1350}});
add('Invalid product body','POST','/api/Products',400,{auth:'admin',body:{name:'',price:-1}});
add('Missing product','GET','/api/Products/2147483647',404);

group='04 Addresses';
add('Create customer address','POST','/api/addresses',201,{auth:'customer',body:address,save:['addressId','j.id']});
add('List own addresses','GET','/api/addresses',200,{auth:'customer'});
add('Get own address','GET','/api/addresses/{{addressId}}',200,{auth:'customer'});
add('Update own address','PUT','/api/addresses/{{addressId}}',204,{auth:'customer',body:{...address,addressLine1:'Updated test address'}});
add('Other user cannot read address','GET','/api/addresses/{{addressId}}',404,{auth:'other'});
add('Anonymous addresses denied','GET','/api/addresses',401);

group='05 Store settings';
add('Create/update store settings','PUT','/api/admin/settings',200,{auth:'admin',body:{storeName:'Postman Test Store',description:'Isolated settings',city:'Kurunegala',address:'Test address',contactPhone:'0112345678',contactEmail:'store@example.test',deliveryRadiusKm:5,baseDeliveryFee:250,feePerKm:50,openingTime:'09:00:00',closingTime:'19:00:00',isDeliveryEnabled:true}});
add('Read Admin settings','GET','/api/admin/settings',200,{auth:'admin'});
add('Read public store settings','GET','/api/store/settings',200);
add('Read delivery info','GET','/api/store/delivery-info',200);
add('Change store status','PATCH','/api/admin/settings/status',204,{auth:'admin',body:{isStoreOpen:false}});
add('Public store reflects status','GET','/api/store/settings',200,{checks:[check('Store status saved',`pm.expect(pm.response.json().isStoreOpen).to.eql(false);`)]});
add('Customer cannot change settings','PATCH','/api/admin/settings/status',403,{auth:'customer',body:{isStoreOpen:true}});

group='06 Marketing';
add('Create banner','POST','/api/admin/marketing/banners',201,{auth:'admin',body:banner,save:['bannerId','j.id']});
add('List Admin banners','GET','/api/admin/marketing/banners',200,{auth:'admin'});
add('Get banner','GET','/api/admin/marketing/banners/{{bannerId}}',200,{auth:'admin'});
add('Update banner','PUT','/api/admin/marketing/banners/{{bannerId}}',200,{auth:'admin',body:{...banner,title:'Updated Postman banner'}});
add('Read active public banners','GET','/api/marketing/banners',200,{checks:[check('Active banner exists',`pm.expect(pm.response.json().some(x=>x.id==pm.collectionVariables.get('bannerId'))).to.eql(true);`)]});
add('Anonymous Admin banners denied','GET','/api/admin/marketing/banners',401);

group='07 Coupons';
add('Create coupon','POST','/api/admin/coupons',201,{auth:'admin',body:coupon,save:['couponId','j.id']});
add('List coupons','GET','/api/admin/coupons',200,{auth:'admin'});
add('Get coupon','GET','/api/admin/coupons/{{couponId}}',200,{auth:'admin'});
add('Update coupon','PUT','/api/admin/coupons/{{couponId}}',200,{auth:'admin',body:{...coupon,discountType:'Fixed',discountValue:500}});
add('Validate coupon against own cart','POST','/api/coupons/validate',200,{auth:'customer',body:{code:'postman10',userId:num('otherUserId'),subtotal:1},checks:[check('Server-side cart and prices',`const j=pm.response.json();pm.expect(j.isValid).to.eql(true);pm.expect(j.subtotal).to.eql(9000);pm.expect(j.discountAmount).to.eql(500);`)]});
add('Duplicate normalized coupon code','POST','/api/admin/coupons',409,{auth:'admin',body:{...coupon,code:'postman10'}});
add('Deactivate coupon','PATCH','/api/admin/coupons/{{couponId}}/status',204,{auth:'admin',body:{isActive:false}});
add('Inactive coupon validation','POST','/api/coupons/validate',200,{auth:'customer',body:{code:'POSTMAN10'},checks:[check('Inactive coupon rejected',`pm.expect(pm.response.json().isValid).to.eql(false);`)]});

group='08 Reviews';
add('Public approved product reviews','GET','/api/products/{{fixtureProductId}}/reviews',200,{checks:[check('Approved fixture present',`pm.expect(pm.response.json()).to.be.an('array').that.is.not.empty;`)]});
add('Public average rating','GET','/api/products/{{fixtureProductId}}/reviews/rating',200,{checks:[check('Approved rating only',`pm.expect(pm.response.json().averageRating).to.eql(4);`)]});
add('Create verified purchase review','POST','/api/products/{{fixtureProductId}}/reviews',201,{auth:'customer',body:review,save:['reviewId','j.id']});
add('Duplicate product/order review rejected','POST','/api/products/{{fixtureProductId}}/reviews',400,{auth:'customer',body:review});
add('List moderation reviews','GET','/api/admin/reviews',200,{auth:'admin'});
add('Approve review as Admin','PATCH','/api/admin/reviews/{{reviewId}}/status',204,{auth:'admin',body:{status:'Approved'}});
add('Approved review affects average','GET','/api/products/{{fixtureProductId}}/reviews/rating',200,{checks:[check('Average includes approval',`pm.expect(pm.response.json().averageRating).to.eql(4.5);`)]});
add('Customer cannot approve review','PATCH','/api/admin/reviews/{{reviewId}}/status',403,{auth:'customer',body:{status:'Approved'}});
add('Other user cannot edit review','PUT','/api/reviews/{{reviewId}}',404,{auth:'other',body:review});
add('Update own review','PUT','/api/reviews/{{reviewId}}',204,{auth:'customer',body:{...review,rating:3,comment:'Updated review'}});
add('Review edits need reapproval','GET','/api/products/{{fixtureProductId}}/reviews/rating',200,{checks:[check('Edited review hidden',`pm.expect(pm.response.json().averageRating).to.eql(4);`)]});

group='09 Notifications';
add('List own notifications','GET','/api/notifications',200,{auth:'customer'});
add('Unread notification count','GET','/api/notifications/unread-count',200,{auth:'customer',checks:[check('Fixture unread count',`pm.expect(pm.response.json().count).to.eql(2);`)]});
add('Mark own notification read','PATCH','/api/notifications/{{notificationId}}/read',204,{auth:'customer'});
add('Mark all own notifications read','PATCH','/api/notifications/read-all',200,{auth:'customer',checks:[check('One remaining unread updated',`pm.expect(pm.response.json().updatedCount).to.eql(1);`)]});
add('Other user cannot delete notification','DELETE','/api/notifications/{{notificationId}}',404,{auth:'other'});
add('Delete own notification','DELETE','/api/notifications/{{notificationId}}',204,{auth:'customer'});

group='10 Dashboard and analytics';
add('Admin dashboard summary','GET','/api/admin/dashboard/summary',200,{auth:'admin',checks:[check('Seeded orders counted',`pm.expect(pm.response.json().totalOrders).to.be.at.least(3);`)]});
for(const report of ['revenue','categories','top-products','orders']) add('Analytics '+report,'GET','/api/admin/analytics/'+report+range,200,{auth:'admin'});
add('Invalid analytics date range','GET','/api/admin/analytics/revenue?start={{end}}&end={{start}}',400,{auth:'admin'});
add('Customer cannot read analytics','GET','/api/admin/analytics/orders'+range,403,{auth:'customer'});

group='11 Reports and exports';
for(const report of ['sales','products','payments','deliveries']) {
  add('JSON report '+report,'GET','/api/admin/reports/'+report+range,200,{auth:'admin',checks:[check('Report has seeded data',`pm.expect(pm.response.json()).to.be.an('array').that.is.not.empty;`)]});
  add('CSV export '+report,'GET','/api/admin/reports/export/'+report+'/csv'+range,200,{auth:'admin',checks:[check('CSV download',`pm.expect(pm.response.headers.get('Content-Type')).to.include('text/csv');pm.expect(pm.response.headers.get('Content-Disposition')).to.include('.csv');`)]});
}
for(const report of ['sales','products']) add('Excel export '+report,'GET','/api/admin/reports/export/'+report+'/excel'+range,200,{auth:'admin',checks:[check('Excel download',`pm.expect(pm.response.headers.get('Content-Type')).to.include('spreadsheetml');pm.expect(pm.response.headers.get('Content-Disposition')).to.include('.xlsx');`)]});
add('Missing report dates','GET','/api/admin/reports/sales',400,{auth:'admin'});

group='12 Product images';
add('List product images','GET','/api/products/{{fixtureProductId}}/images',200);
add('Upload product image','POST','/api/products/{{fixtureProductId}}/images',201,{auth:'admin',upload:true,save:['uploadedImageId','j.id']});
add('Read SQL image bytes','GET','/api/products/{{fixtureProductId}}/images/{{uploadedImageId}}/content',200,{checks:[check('PNG served from SQL',`pm.expect(pm.response.headers.get('Content-Type')).to.include('image/png');`)]});
add('Set primary image','PATCH','/api/products/{{fixtureProductId}}/images/{{imageId}}/primary',204,{auth:'admin'});
add('Delete product image','DELETE','/api/products/{{fixtureProductId}}/images/{{imageId}}',204,{auth:'admin'});

group='13 Profile and authorization checks';
add('User profile endpoint','GET','/api/users/me',200,{auth:'customer'});
add('Anonymous product create must require authorization','POST','/api/Products',[401,403],{body:{...product,name:'Authorization probe'},save:['anonymousProductId','j.id']});
add('Anonymous product update must require authorization','PUT','/api/Products/{{productId}}',[401,403],{body:{...product,name:'Authorization probe updated'}});
add('Anonymous product delete must require authorization','DELETE','/api/Products/{{productId}}',[401,403]);

group='14 Cleanup test records';
add('Delete own review','DELETE','/api/reviews/{{reviewId}}',204,{auth:'customer'});
add('Delete own address','DELETE','/api/addresses/{{addressId}}',204,{auth:'customer'});
add('Delete SQL product','DELETE','/api/Products/{{productId}}',204,{auth:'admin'});
add('Deactivate banner','DELETE','/api/admin/marketing/banners/{{bannerId}}',204,{auth:'admin'});
add('Deactivate category','DELETE','/api/categories/{{categoryId}}',204,{auth:'admin'});

group='15 Cookie authentication';
add('Cookie login','POST','/api/auth/login',200,{body:{email:'{{customerEmail}}',password:'{{customerPassword}}'}});
add('Cookie-authenticated profile','GET','/api/auth/me',200);
add('Cookie logout','POST','/api/auth/logout',204);
add('Cookie logout removes access','GET','/api/auth/me',401);

group='16 SQL cart and checkout';
add('Open store for checkout','PATCH','/api/admin/settings/status',204,{auth:'admin',body:{isStoreOpen:true}});
add('Create checkout address','POST','/api/addresses',201,{auth:'customer',body:address,save:['commerceAddressId','j.id']});
add('Read SQL cart','GET','/api/cart',200,{auth:'customer'});
add('Add SQL cart item','POST','/api/cart/items',201,{auth:'customer',body:{productId:num('fixtureProductId'),quantity:1},save:['cartItemId','j.id']});
add('Update SQL cart item','PUT','/api/cart/items/{{cartItemId}}',204,{auth:'customer',body:{quantity:1}});
add('Other customer cannot change cart item','PUT','/api/cart/items/{{cartItemId}}',404,{auth:'other',body:{quantity:2}});
add('Reactivate checkout coupon','PATCH','/api/admin/coupons/{{couponId}}/status',204,{auth:'admin',body:{isActive:true}});
add('Create order with SQL totals','POST','/api/orders',201,{auth:'customer',body:{addressId:num('commerceAddressId'),couponCode:'POSTMAN10',subtotal:1,totalAmount:1},save:['commerceOrderId','j.id'],checks:[check('Server price, fee and discount',`const j=pm.response.json();pm.expect(j.subtotal).to.eql(4500);pm.expect(j.discountAmount).to.eql(500);pm.expect(j.deliveryFee).to.eql(250);pm.expect(j.totalAmount).to.eql(4250);`)]});
add('Checkout clears SQL cart','GET','/api/cart',200,{auth:'customer',checks:[check('Cart items cleared',`pm.expect(pm.response.json().items).to.have.length(0);`)]});
add('List own SQL orders','GET','/api/orders',200,{auth:'customer'});
add('Read own SQL order','GET','/api/orders/{{commerceOrderId}}',200,{auth:'customer'});
add('Other user cannot read order','GET','/api/orders/{{commerceOrderId}}',404,{auth:'other'});
add('List Admin SQL orders','GET','/api/admin/orders',200,{auth:'admin'});
add('Customer cannot change order status','PATCH','/api/admin/orders/{{commerceOrderId}}/status',403,{auth:'customer',body:{status:'Confirmed'}});
add('Initiate pending Card record','POST','/api/payments/initiate',200,{auth:'customer',body:{orderId:num('commerceOrderId'),paymentMethod:'Card',amount:1,status:'Paid'},checks:[check('Client cannot fake payment amount or status',`const j=pm.response.json();pm.expect(j.amount).to.eql(4250);pm.expect(j.status).to.eql('Pending');pm.expect(j.checkoutUrl).to.eql(null);`)]});
add('Select cash on delivery','POST','/api/payments/orders/{{commerceOrderId}}/cod',200,{auth:'customer',checks:[check('COD remains pending until delivery',`pm.expect(pm.response.json().status).to.eql('Pending');`)]});
add('Repeat COD selection is idempotent','POST','/api/payments/orders/{{commerceOrderId}}/cod',200,{auth:'customer'});
add('Read own SQL payment','GET','/api/payments/orders/{{commerceOrderId}}',200,{auth:'customer'});
add('Other user cannot read payment','GET','/api/payments/orders/{{commerceOrderId}}',404,{auth:'other'});

group='17 SQL delivery workflow';
for(const status of ['Confirmed','Preparing','Ready']) add('Order becomes '+status,'PATCH','/api/admin/orders/{{commerceOrderId}}/status',204,{auth:'admin',body:{status}});
add('Create SQL delivery','POST','/api/admin/deliveries',201,{auth:'admin',body:{orderId:num('commerceOrderId'),deliveryMethod:'Own'},save:['deliveryId','j.id']});
add('Duplicate delivery rejected','POST','/api/admin/deliveries',409,{auth:'admin',body:{orderId:num('commerceOrderId'),deliveryMethod:'Own'}});
add('List Admin deliveries','GET','/api/admin/deliveries',200,{auth:'admin'});
add('List pending deliveries','GET','/api/admin/deliveries/pending',200,{auth:'admin'});
add('Assign delivery rider','PATCH','/api/admin/deliveries/{{deliveryId}}/assign',204,{auth:'admin',body:{riderName:'Test Rider',riderPhone:'0771234567'}});
add('Cannot skip delivery statuses','PATCH','/api/admin/deliveries/{{deliveryId}}/status',409,{auth:'admin',body:{status:'Delivered'}});
for(const status of ['PickedUp','OutForDelivery','Delivered']) add('Delivery becomes '+status,'PATCH','/api/admin/deliveries/{{deliveryId}}/status',204,{auth:'admin',body:{status}});
add('Read own delivery','GET','/api/deliveries/orders/{{commerceOrderId}}',200,{auth:'customer'});
add('Other customer cannot read delivery','GET','/api/deliveries/orders/{{commerceOrderId}}',404,{auth:'other'});
add('COD paid after Admin confirms delivery','GET','/api/payments/orders/{{commerceOrderId}}',200,{auth:'customer',checks:[check('COD amount paid',`pm.expect(pm.response.json().status).to.eql('Paid');`)]});
add('Create review from real SQL order','POST','/api/products/{{fixtureProductId}}/reviews',201,{auth:'customer',body:{orderId:num('commerceOrderId'),rating:5,comment:'Persistent SQL workflow review'},save:['persistentReviewId','j.id']});

group='18 SQL cancellation and cart changes';
add('Create cancellable cart item','POST','/api/cart/items',201,{auth:'customer',body:{productId:num('fixtureProductId'),quantity:1}});
add('Create cancellable order','POST','/api/orders',201,{auth:'customer',body:{addressId:num('commerceAddressId')},save:['cancelOrderId','j.id']});
add('Cancel own order','PATCH','/api/orders/{{cancelOrderId}}/cancel',204,{auth:'customer'});
add('Repeat cancellation does not restock twice','PATCH','/api/orders/{{cancelOrderId}}/cancel',204,{auth:'customer'});
add('Stock reflects one completed purchase','GET','/api/Products/{{fixtureProductId}}',200,{checks:[check('Stock is 9',`pm.expect(pm.response.json().stockQuantity).to.eql(9);`)]});
add('Create removable cart item','POST','/api/cart/items',201,{auth:'customer',body:{productId:num('fixtureProductId'),quantity:1},save:['cartItemId','j.id']});
add('Remove SQL cart item','DELETE','/api/cart/items/{{cartItemId}}',204,{auth:'customer'});
add('Clear SQL cart','DELETE','/api/cart',204,{auth:'customer'});
add('Leave persisted cart for restart verification','POST','/api/cart/items',201,{auth:'customer',body:{productId:num('fixtureProductId'),quantity:2}});
add('Referenced address cannot be deleted','DELETE','/api/addresses/{{commerceAddressId}}',409,{auth:'customer'});
add('Customer cannot delete product','DELETE','/api/Products/{{fixtureProductId}}',403,{auth:'customer'});
add('Referenced product cannot be deleted','DELETE','/api/Products/{{fixtureProductId}}',409,{auth:'admin'});

const published = Object.entries(spec.paths).flatMap(([route,operations])=>Object.keys(operations).filter(method=>['get','post','put','patch','delete'].includes(method)).map(method=>method.toUpperCase()+' '+route.toLowerCase()));
const missing = published.filter(endpoint=>!coverage.has(endpoint));
if(missing.length) throw new Error('Missing endpoint coverage: '+missing.join(', '));
const variables = {...fixture.values, adminToken:'',customerToken:'',otherToken:'',categoryId:'',productId:'',addressId:'',bannerId:'',couponId:'',reviewId:'',anonymousProductId:'',uploadedImageId:''};
const collection={info:{_postman_id:crypto.randomUUID(),name:'TheSecret.API — all endpoints, one by one',description:'Stateful checks for every published route. Uses an isolated API and SQL database. See Tests/Postman/README.md before running mutations.',schema:'https://schema.getpostman.com/json/collection/v2.1.0/collection.json'},variable:Object.entries(variables).map(([key,value])=>({key,value,type:'string'})),item:[...groups].map(([name,item])=>({name,item}))};
fs.writeFileSync(path.join(directory,'results','TheSecret.API.runtime.postman_collection.json'),JSON.stringify(collection,null,2));
const template=JSON.parse(JSON.stringify(collection));
for(const variable of template.variable) {
  if(/password|token/i.test(variable.key)) variable.value='';
  if(variable.key==='baseUrl') variable.value='http://localhost:5206';
}
fs.writeFileSync(path.join(directory,'TheSecret.API.postman_collection.json'),JSON.stringify(template,null,2));
fs.writeFileSync(path.join(directory,'results','coverage.json'),JSON.stringify({publishedEndpoints:published.length,coveredEndpoints:published.length,requestCount:sequence,missingEndpoints:missing,endpoints:published},null,2));
console.log(`Generated ${sequence} sequential requests covering all ${published.length} published endpoints.`);
